using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AtelierPC.Core.Disks;

public static class SmartEvaluator
{
	private static readonly int[] LifeAttributes = new int[6] { 231, 233, 202, 169, 177, 173 };

	public static string Label(DiskHealth h)
	{
		return h switch
		{
			DiskHealth.Bon => "Bon", 
			DiskHealth.Prudence => "Prudence", 
			DiskHealth.Mauvais => "Mauvais", 
			_ => "Inconnu", 
		};
	}

	public static SmartEvaluation Evaluate(SmartReport r)
	{
		List<string> reasons = new List<string>();
		List<string> list = new List<string>();
		DiskHealth health = DiskHealth.Bon;
		if (r.SmartPassed == false)
		{
			Worse(DiskHealth.Mauvais, "Le disque se déclare lui-même défaillant (état SMART : ÉCHEC).");
		}
		if ((r.ExitStatus & 8) != 0 && r.SmartPassed != false)
		{
			Worse(DiskHealth.Mauvais, "smartctl signale un disque défaillant.");
		}
		foreach (SmartAttribute item in r.Attributes.Where((SmartAttribute a) => a.BelowThreshold))
		{
			Worse(item.Prefailure ? DiskHealth.Mauvais : DiskHealth.Prudence, $"{item.FrenchName} (#{item.Id}) sous son seuil de défaillance ({item.Value} ≤ {item.Threshold}).");
		}
		CountAttr(5, "secteur(s) réalloué(s)");
		CountAttr(197, "secteur(s) en attente de réallocation");
		CountAttr(198, "secteur(s) irrécupérable(s)");
		if (!r.IsSsd)
		{
			CountAttr(10, "tentative(s) de redémarrage du moteur");
		}
		int? num = null;
		double? terabytesWritten = null;
		NvmeHealth nvme = r.Nvme;
		if ((object)nvme != null)
		{
			if (nvme.Has("percentage_used"))
			{
				num = Math.Clamp(100 - nvme.PercentageUsed, 0, 100);
			}
			if (nvme.Has("data_units_written"))
			{
				terabytesWritten = nvme.TerabytesWritten;
			}
			if (nvme.CriticalWarning != 0)
			{
				Worse(DiskHealth.Mauvais, "Avertissement critique NVMe (" + DescribeCriticalWarning(nvme.CriticalWarning) + ").");
			}
			if (nvme.SpareThreshold > 0 && nvme.AvailableSpare < nvme.SpareThreshold)
			{
				Worse(DiskHealth.Mauvais, $"Réserve de cellules épuisée ({nvme.AvailableSpare} % < seuil {nvme.SpareThreshold} %).");
			}
			if (nvme.PercentageUsed >= 100)
			{
				Worse(DiskHealth.Mauvais, $"Durée de vie prévue par le fabricant dépassée ({nvme.PercentageUsed} % utilisés).");
			}
			else if (nvme.PercentageUsed >= 90)
			{
				Worse(DiskHealth.Prudence, $"Usure élevée : {nvme.PercentageUsed} % de la durée de vie prévue.");
			}
			if (nvme.MediaErrors > 0)
			{
				Worse(DiskHealth.Prudence, $"{nvme.MediaErrors} erreur(s) de données irrécupérable(s) enregistrée(s).");
			}
		}
		else if (r.IsSsd)
		{
			SmartAttribute smartAttribute = LifeAttributes.Select(r.Attribute).FirstOrDefault((SmartAttribute a) =>
			{
				if ((object)a != null)
				{
					int value = a.Value;
					if (value > 0)
					{
						return value <= 100;
					}
					return false;
				}
				return false;
			});
			if ((object)smartAttribute != null)
			{
				num = smartAttribute.Value;
				if (num <= 10)
				{
					Worse(DiskHealth.Prudence, $"Durée de vie restante estimée faible : {num} %.");
				}
			}
			terabytesWritten = AtaTerabytesWritten(r);
		}
		int? temperatureC = r.TemperatureC;
		if (temperatureC.HasValue)
		{
			int valueOrDefault = temperatureC.GetValueOrDefault();
			int num2 = (r.IsSsd ? 70 : 55);
			if (valueOrDefault >= num2)
			{
				Worse(DiskHealth.Prudence, $"Température élevée : {valueOrDefault} °C.");
			}
		}
		if (health == DiskHealth.Bon)
		{
			NvmeHealth nvme2 = r.Nvme;
			if (((object)nvme2 != null && !nvme2.Complete) || (r.Attributes.Count == 0 && (object)r.Nvme == null && !r.SmartPassed.HasValue))
			{
				health = DiskHealth.Inconnu;
				reasons.Add("Données SMART incomplètes ou indisponibles.");
			}
		}
		switch (health)
		{
		case DiskHealth.Mauvais:
			list.Add("Sauvegarder ou cloner les données immédiatement, puis remplacer le disque.");
			list.Add("Éviter toute écriture et tout CHKDSK : chaque accès peut aggraver l'état du disque.");
			break;
		case DiskHealth.Prudence:
		{
			list.Add("Sauvegarder les données du client et surveiller l'évolution (relancer l'analyse dans quelques semaines).");
			SmartAttribute smartAttribute2 = r.Attribute(197);
			if ((object)smartAttribute2 == null || smartAttribute2.Raw <= 0)
			{
				smartAttribute2 = r.Attribute(198);
				if ((object)smartAttribute2 == null || smartAttribute2.Raw <= 0)
				{
					break;
				}
			}
			list.Add("Secteurs instables : privilégier un clonage avant toute réparation.");
			break;
		}
		}
		return new SmartEvaluation(health, num, terabytesWritten, reasons, list);
		void CountAttr(int id, string what)
		{
			SmartAttribute smartAttribute3 = r.Attribute(id);
			if ((object)smartAttribute3 != null && smartAttribute3.Raw > 0)
			{
				Worse(DiskHealth.Prudence, $"{smartAttribute3.Raw.ToString("N0", CultureInfo.GetCultureInfo("fr-FR"))} {what} (#{id}).");
			}
		}
		void Worse(DiskHealth h, string reason)
		{
			if (h > health)
			{
				health = h;
			}
			reasons.Add(reason);
		}
	}

	public static double? AtaTerabytesWritten(SmartReport r)
	{
		foreach (SmartAttribute attribute in r.Attributes)
		{
			switch (attribute.Name)
			{
			case "Total_LBAs_Written":
				return (double)attribute.Raw * 512.0 / 1000000000000.0;
			case "Host_Writes_32MiB":
				return (double)attribute.Raw * 32.0 * 1024.0 * 1024.0 / 1000000000000.0;
			case "Host_Writes_GiB":
			case "Lifetime_Writes_GiB":
			case "Total_Writes_GiB":
				return (double)attribute.Raw * 1024.0 * 1024.0 * 1024.0 / 1000000000000.0;
			}
		}
		return null;
	}

	public static string DescribeCriticalWarning(int w)
	{
		List<string> list = new List<string>();
		if ((w & 1) != 0)
		{
			list.Add("réserve faible");
		}
		if ((w & 2) != 0)
		{
			list.Add("température hors limites");
		}
		if ((w & 4) != 0)
		{
			list.Add("fiabilité dégradée");
		}
		if ((w & 8) != 0)
		{
			list.Add("passé en lecture seule");
		}
		if ((w & 0x10) != 0)
		{
			list.Add("sauvegarde de la mémoire volatile défaillante");
		}
		if (list.Count != 0)
		{
			return string.Join(", ", list);
		}
		return $"code {w}";
	}
}
