using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Disks;

namespace AtelierPC.Core.Diagnostics;

public static class PcScoreCalculator
{
	public const double CpuSingleReference = 1000.0;

	public const double CpuMultiReference = 7500.0;

	public static string GradeFor(int total)
	{
		if (total >= 70)
		{
			if (total >= 85)
			{
				return "Excellent";
			}
			return "Bon";
		}
		if (total >= 50)
		{
			return "Moyen";
		}
		return "À revoir";
	}

	public static string CommentFor(int total)
	{
		if (total >= 70)
		{
			if (total >= 85)
			{
				return "PC en très bon état, rien d'urgent à prévoir.";
			}
			return "PC en bon état ; quelques améliorations possibles.";
		}
		if (total >= 50)
		{
			return "PC utilisable mais plusieurs points méritent une intervention.";
		}
		return "PC en mauvais état : intervention recommandée avant de le rendre au client.";
	}

	public static PcScoreResult Compute(DiagnosticData d, IReadOnlyList<DiskHealthLine> disks, BenchResults? bench, double? cpuTempC, DateTime now, string machine)
	{
		List<string> list = new List<string>();
		ScoreCategory item = Performance(d, disks, bench, list);
		ScoreCategory item2 = Storage(d, disks, list);
		ScoreCategory item3 = Windows(d, now, list);
		ScoreCategory item4 = Security(d, list);
		ScoreCategory item5 = BatteryThermal(d, cpuTempC, bench?.Gpu?.MaxTemperatureC, list);
		List<ScoreCategory> list2 = new List<ScoreCategory> { item, item2, item3, item4, item5 };
		double num = list2.Sum((ScoreCategory c) => c.Max);
		double num2 = list2.Sum((ScoreCategory c) => c.Points);
		int num3 = ((num > 0.0) ? ((int)Math.Round(num2 * 100.0 / num)) : 0);
		if (disks.Any((DiskHealthLine x) => x.Health == DiskHealth.Mauvais) && num3 > 45)
		{
			num3 = 45;
			list.Insert(0, "Note plafonnée à 45 : un disque est en mauvais état.");
		}
		return new PcScoreResult
		{
			Date = now,
			MachineName = machine,
			Total = num3,
			Grade = GradeFor(num3),
			Comment = CommentFor(num3),
			Categories = list2,
			Recommendations = list.Distinct().ToList(),
			UsedBenchmarks = (bench?.Cpu != null || bench?.Disk != null)
		};
	}

	private static ScoreCategory Performance(DiagnosticData d, IReadOnlyList<DiskHealthLine> disks, BenchResults? bench, List<string> recs)
	{
		ScoreCategory scoreCategory = new ScoreCategory
		{
			Name = "Performances",
			Max = 30.0
		};
		CpuBenchResult cpuBenchResult = bench?.Cpu;
		if (cpuBenchResult != null)
		{
			double num = Math.Clamp(0.4 * Math.Min(1.2, cpuBenchResult.SingleThread / 1000.0) + 0.6 * Math.Min(1.2, cpuBenchResult.MultiThread / 7500.0), 0.0, 1.0) * 12.0;
			scoreCategory.Points += num;
			scoreCategory.Details.Add($"Processeur (test) : {cpuBenchResult.SingleThread:0} pts sur un cœur, {cpuBenchResult.MultiThread:0} pts sur {cpuBenchResult.Threads} threads → {num:0.#}/12");
		}
		else
		{
			int? cpuThreads = d.CpuThreads;
			if (cpuThreads.HasValue)
			{
				int valueOrDefault = cpuThreads.GetValueOrDefault();
				double num2 = ((valueOrDefault >= 12) ? 11 : ((valueOrDefault >= 8) ? 9 : ((valueOrDefault >= 4) ? 6 : ((valueOrDefault < 2) ? 1 : 3))));
				scoreCategory.Points += num2;
				scoreCategory.Details.Add($"Processeur (estimation, {valueOrDefault} threads) → {num2}/12 · lancez le test processeur pour une mesure réelle");
			}
			else
			{
				scoreCategory.Max -= 12.0;
			}
		}
		double? ramGb = d.RamGb;
		if (ramGb.HasValue)
		{
			double valueOrDefault2 = ramGb.GetValueOrDefault();
			double num3 = ((valueOrDefault2 >= 15.0) ? 8 : ((valueOrDefault2 >= 7.5) ? 6 : ((valueOrDefault2 >= 3.5) ? 3 : 0)));
			scoreCategory.Points += num3;
			scoreCategory.Details.Add($"Mémoire : {valueOrDefault2:0.#} Go → {num3}/8");
			if (valueOrDefault2 < 7.5)
			{
				recs.Add($"Ajouter de la mémoire : {valueOrDefault2:0.#} Go est juste pour Windows {((d.IsWindows11 == true) ? "11" : "10")} (8 Go minimum conseillés, 16 Go confortables).");
			}
		}
		else
		{
			scoreCategory.Max -= 8.0;
		}
		DiskHealthLine diskHealthLine = disks.FirstOrDefault((DiskHealthLine x) => x.IsSystem);
		DiskBenchResult diskBenchResult = bench?.Disk;
		if (diskBenchResult != null)
		{
			double num4 = ((diskBenchResult.SeqReadMBps >= 2000.0) ? 10 : ((diskBenchResult.SeqReadMBps >= 450.0) ? 8 : ((diskBenchResult.SeqReadMBps >= 250.0) ? 5 : 2)));
			if (diskBenchResult.Random4kReadIops < 2000.0)
			{
				num4 = Math.Min(num4, 3.0);
			}
			scoreCategory.Points += num4;
			scoreCategory.Details.Add($"Disque système (test) : lecture {diskBenchResult.SeqReadMBps:0} Mo/s, {diskBenchResult.Random4kReadIops:0} IOPS en 4 Ko → {num4}/10");
			if (num4 <= 3.0)
			{
				recs.Add("Remplacer le disque dur système par un SSD : c'est l'amélioration la plus visible pour le client.");
			}
		}
		else if (diskHealthLine != null)
		{
			double num5 = (diskHealthLine.IsNvme ? 10 : (diskHealthLine.IsSsd ? 8 : 2));
			scoreCategory.Points += num5;
			scoreCategory.Details.Add($"Disque système : {diskHealthLine.Media} → {num5}/10");
			if (!diskHealthLine.IsSsd)
			{
				recs.Add("Remplacer le disque dur système par un SSD : c'est l'amélioration la plus visible pour le client.");
			}
		}
		else
		{
			scoreCategory.Max -= 10.0;
		}
		return scoreCategory;
	}

	private static ScoreCategory Storage(DiagnosticData d, IReadOnlyList<DiskHealthLine> disks, List<string> recs)
	{
		ScoreCategory scoreCategory = new ScoreCategory
		{
			Name = "Stockage",
			Max = 20.0
		};
		int? lifePercent;
		if (disks.Count > 0)
		{
			DiskHealth diskHealth = disks.Max((DiskHealthLine x) => x.Health);
			double num = diskHealth switch
			{
				DiskHealth.Bon => 12, 
				DiskHealth.Prudence => 5, 
				DiskHealth.Mauvais => 0, 
				_ => 8, 
			};
			scoreCategory.Points += num;
			foreach (DiskHealthLine disk in disks)
			{
				List<string> details = scoreCategory.Details;
				string model = disk.Model;
				string text = SmartEvaluator.Label(disk.Health);
				lifePercent = disk.LifePercent;
				string text2;
				if (lifePercent.HasValue)
				{
					int valueOrDefault = lifePercent.GetValueOrDefault();
					text2 = $", durée de vie {valueOrDefault} %";
				}
				else
				{
					text2 = "";
				}
				details.Add(model + " : " + text + text2);
			}
			switch (diskHealth)
			{
			case DiskHealth.Mauvais:
				recs.Add("Sauvegarder les données et remplacer le disque en mauvais état.");
				break;
			case DiskHealth.Prudence:
				recs.Add("Sauvegarder les données : un disque montre des signes d'usure (voir Récupération › Santé SMART).");
				break;
			}
		}
		else
		{
			scoreCategory.Max -= 12.0;
			scoreCategory.Details.Add("Santé SMART non lue (outil absent ou disques non compatibles).");
		}
		VolumeInfo systemVolume = d.SystemVolume;
		if (systemVolume != null && systemVolume.SizeGb > 0.0)
		{
			double num2 = ((systemVolume.FreePercent >= 20 && systemVolume.FreeGb >= 30.0) ? 8 : ((systemVolume.FreePercent >= 10 && systemVolume.FreeGb >= 15.0) ? 4 : 0));
			scoreCategory.Points += num2;
			scoreCategory.Details.Add($"Espace libre sur {systemVolume.Letter} : {systemVolume.FreeGb:0} Go ({systemVolume.FreePercent} %) → {num2}/8");
			if (num2 < 8.0)
			{
				recs.Add($"Libérer de l'espace sur {systemVolume.Letter} (Maintenance › Nettoyer Windows) : {systemVolume.FreeGb:0} Go libres seulement.");
			}
		}
		else
		{
			scoreCategory.Max -= 8.0;
		}
		lifePercent = d.DiskErrors30d;
		if (lifePercent.HasValue && lifePercent.GetValueOrDefault() > 0)
		{
			scoreCategory.Points = Math.Max(0.0, scoreCategory.Points - 3.0);
			scoreCategory.Details.Add($"{d.DiskErrors30d} erreur(s) disque dans les journaux sur 30 jours (−3)");
			recs.Add("Erreurs disque dans les journaux de Windows : vérifier la surface du disque (Récupération › Analyse de surface).");
		}
		return scoreCategory;
	}

	private static ScoreCategory Windows(DiagnosticData d, DateTime now, List<string> recs)
	{
		ScoreCategory scoreCategory = new ScoreCategory
		{
			Name = "Windows",
			Max = 20.0
		};
		bool? activated = d.Activated;
		if (activated.HasValue)
		{
			bool valueOrDefault = activated == true;
			scoreCategory.Points += (valueOrDefault ? 5 : 0);
			scoreCategory.Details.Add(valueOrDefault ? "Windows activé → 5/5" : "Windows NON activé → 0/5");
			if (!valueOrDefault)
			{
				recs.Add("Activer Windows (licence absente ou non reconnue).");
			}
		}
		else
		{
			scoreCategory.Max -= 5.0;
		}
		activated = d.IsWindows11;
		if (activated.HasValue)
		{
			bool valueOrDefault2 = activated == true;
			double num = ((!valueOrDefault2) ? 1 : 5);
			scoreCategory.Points += num;
			scoreCategory.Details.Add(valueOrDefault2 ? ("Windows 11 " + d.OsDisplayVersion + " → 5/5") : ("Windows 10 " + d.OsDisplayVersion + " : support terminé depuis octobre 2025 → 1/5"));
			if (!valueOrDefault2)
			{
				recs.Add("Passer à Windows 11 si le PC est compatible (Préparation › Mettre à niveau Windows), sinon informer le client de la fin du support de Windows 10.");
			}
		}
		else
		{
			scoreCategory.Max -= 5.0;
		}
		int? num2 = d.DaysSinceLastUpdate(now);
		if (num2.HasValue)
		{
			int valueOrDefault3 = num2.GetValueOrDefault();
			double num3 = ((valueOrDefault3 <= 45) ? 5 : ((valueOrDefault3 <= 90) ? 3 : 0));
			scoreCategory.Points += num3;
			scoreCategory.Details.Add($"Dernière mise à jour il y a {valueOrDefault3} jour(s) → {num3}/5");
			if (num3 < 5.0)
			{
				recs.Add("Lancer Windows Update (Préparation).");
			}
		}
		else
		{
			scoreCategory.Max -= 5.0;
		}
		double num4 = 5.0;
		List<string> list = new List<string>();
		num2 = d.Crashes30d;
		if (num2.HasValue && num2.GetValueOrDefault() > 0)
		{
			num4 -= (double)Math.Min(3, d.Crashes30d.Value);
			list.Add($"{d.Crashes30d} écran(s) bleu(s)");
		}
		if (d.DevicesInError.Count > 0)
		{
			num4--;
			list.Add($"{d.DevicesInError.Count} périphérique(s) en erreur");
		}
		num2 = d.WheaErrors30d;
		if (num2.HasValue && num2.GetValueOrDefault() > 0)
		{
			num4--;
			list.Add($"{d.WheaErrors30d} erreur(s) matérielle(s) WHEA");
		}
		num2 = d.UnexpectedShutdowns30d;
		if (num2.HasValue && num2.GetValueOrDefault() > 2)
		{
			num4--;
			list.Add($"{d.UnexpectedShutdowns30d} arrêts brutaux");
		}
		num4 = Math.Max(0.0, num4);
		scoreCategory.Points += num4;
		scoreCategory.Details.Add((list.Count == 0) ? "Stabilité : aucun incident sur 30 jours → 5/5" : $"Stabilité sur 30 jours : {string.Join(", ", list)} → {num4}/5");
		num2 = d.Crashes30d;
		if (num2.HasValue && num2.GetValueOrDefault() > 0)
		{
			recs.Add("Écrans bleus récents : vérifier la mémoire (Diagnostic de la mémoire Windows), les pilotes et les températures.");
		}
		if (d.DevicesInError.Count > 0)
		{
			recs.Add("Installer ou réparer les pilotes des périphériques en erreur.");
		}
		if (d.PendingReboot == true)
		{
			recs.Add("Redémarrer le PC : une mise à jour attend un redémarrage.");
		}
		num2 = d.StartupCount;
		if (num2.HasValue && num2.GetValueOrDefault() > 15)
		{
			recs.Add($"{d.StartupCount} programmes se lancent au démarrage : en désactiver (Maintenance › Programmes au démarrage).");
		}
		return scoreCategory;
	}

	private static ScoreCategory Security(DiagnosticData d, List<string> recs)
	{
		ScoreCategory scoreCategory = new ScoreCategory
		{
			Name = "Sécurité",
			Max = 15.0
		};
		bool hasActiveAntivirus = d.HasActiveAntivirus;
		scoreCategory.Points += (hasActiveAntivirus ? 5 : 0);
		scoreCategory.Details.Add(hasActiveAntivirus ? "Antivirus actif → 5/5" : "Aucun antivirus actif → 0/5");
		if (!hasActiveAntivirus)
		{
			recs.Add("Réactiver la protection en temps réel de Microsoft Defender ou de l'antivirus installé.");
		}
		if (d.DefenderRealtime == true)
		{
			int? defenderSignatureAgeDays = d.DefenderSignatureAgeDays;
			if (defenderSignatureAgeDays.HasValue)
			{
				int valueOrDefault = defenderSignatureAgeDays.GetValueOrDefault();
				double num = ((valueOrDefault <= 7) ? 2 : 0);
				scoreCategory.Points += num;
				scoreCategory.Details.Add($"Définitions antivirus : {valueOrDefault} jour(s) → {num}/2");
				if (num == 0.0)
				{
					recs.Add("Mettre à jour Microsoft Defender (Préparation).");
				}
				goto IL_0144;
			}
		}
		if (hasActiveAntivirus)
		{
			scoreCategory.Points += 2.0;
		}
		else
		{
			scoreCategory.Details.Add("Définitions antivirus → 0/2");
		}
		goto IL_0144;
		IL_0144:
		List<string> firewallOff = d.FirewallOff;
		if (firewallOff != null)
		{
			double num2 = ((firewallOff.Count == 0) ? 3 : 0);
			scoreCategory.Points += num2;
			scoreCategory.Details.Add((firewallOff.Count == 0) ? "Pare-feu actif sur tous les profils → 3/3" : ("Pare-feu désactivé (" + string.Join(", ", firewallOff) + ") → 0/3"));
			if (firewallOff.Count > 0)
			{
				recs.Add("Réactiver le pare-feu Windows.");
			}
		}
		else
		{
			scoreCategory.Max -= 3.0;
		}
		bool? uacEnabled = d.UacEnabled;
		if (uacEnabled.HasValue)
		{
			bool valueOrDefault2 = uacEnabled == true;
			scoreCategory.Points += (valueOrDefault2 ? 2 : 0);
			scoreCategory.Details.Add(valueOrDefault2 ? "Contrôle de compte d'utilisateur actif → 2/2" : "Contrôle de compte d'utilisateur DÉSACTIVÉ → 0/2");
			if (!valueOrDefault2)
			{
				recs.Add("Réactiver le contrôle de compte d'utilisateur (UAC).");
			}
		}
		else
		{
			scoreCategory.Max -= 2.0;
		}
		uacEnabled = d.SecureBoot;
		if (uacEnabled.HasValue)
		{
			bool valueOrDefault3 = uacEnabled == true;
			scoreCategory.Points += (valueOrDefault3 ? 2 : 0);
			scoreCategory.Details.Add(valueOrDefault3 ? "Démarrage sécurisé actif → 2/2" : "Démarrage sécurisé inactif → 0/2");
		}
		else
		{
			scoreCategory.Max -= 2.0;
		}
		uacEnabled = d.TpmPresent;
		if (uacEnabled.HasValue)
		{
			bool valueOrDefault4 = uacEnabled == true;
			bool flag = valueOrDefault4 && (d.TpmVersion ?? string.Empty).StartsWith('2');
			scoreCategory.Points += (flag ? 1 : 0);
			List<string> details = scoreCategory.Details;
			string item;
			if (flag)
			{
				item = "Puce TPM 2.0 → 1/1";
			}
			else
			{
				item = (valueOrDefault4 ? ("Puce TPM " + d.TpmVersion + " (2.0 attendu) → 0/1") : "Pas de puce TPM active → 0/1");
			}
			details.Add(item);
		}
		else
		{
			scoreCategory.Max--;
		}
		return scoreCategory;
	}

	private static ScoreCategory BatteryThermal(DiagnosticData d, double? cpuTempC, double? gpuMaxTempC, List<string> recs)
	{
		ScoreCategory scoreCategory = new ScoreCategory
		{
			Name = "Batterie et températures",
			Max = 15.0
		};
		int? batteryHealthPercent = d.BatteryHealthPercent;
		if (batteryHealthPercent.HasValue)
		{
			int valueOrDefault = batteryHealthPercent.GetValueOrDefault();
			double num = ((valueOrDefault >= 80) ? 10 : ((valueOrDefault >= 60) ? 6 : ((valueOrDefault >= 40) ? 3 : 0)));
			scoreCategory.Points += num;
			List<string> details = scoreCategory.Details;
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(44, 3);
			defaultInterpolatedStringHandler.AppendLiteral("Batterie : ");
			defaultInterpolatedStringHandler.AppendFormatted(valueOrDefault);
			defaultInterpolatedStringHandler.AppendLiteral(" % de sa capacité d'origine");
			batteryHealthPercent = d.BatteryCycles;
			defaultInterpolatedStringHandler.AppendFormatted((batteryHealthPercent.HasValue && batteryHealthPercent.GetValueOrDefault() > 0) ? $", {d.BatteryCycles} cycles" : "");
			defaultInterpolatedStringHandler.AppendLiteral(" → ");
			defaultInterpolatedStringHandler.AppendFormatted(num);
			defaultInterpolatedStringHandler.AppendLiteral("/10");
			details.Add(defaultInterpolatedStringHandler.ToStringAndClear());
			if (valueOrDefault < 60)
			{
				recs.Add($"Proposer le remplacement de la batterie ({valueOrDefault} % de sa capacité d'origine).");
			}
		}
		else
		{
			scoreCategory.Max -= 10.0;
			scoreCategory.Details.Add((d.BatteryPresent == true) ? "Batterie : capacité non communiquée par le fabricant." : "Pas de batterie (PC fixe).");
		}
		if (cpuTempC.HasValue)
		{
			double valueOrDefault2 = cpuTempC.GetValueOrDefault();
			if (valueOrDefault2 > 0.0)
			{
				double num2 = ((valueOrDefault2 < 80.0) ? 5 : ((valueOrDefault2 < 90.0) ? 3 : 0));
				scoreCategory.Points += num2;
				scoreCategory.Details.Add($"Température processeur relevée : {valueOrDefault2:0} °C → {num2}/5");
				if (num2 < 5.0)
				{
					recs.Add("Températures élevées : dépoussiérer, vérifier les ventilateurs et changer la pâte thermique.");
				}
				goto IL_028a;
			}
		}
		scoreCategory.Max -= 5.0;
		scoreCategory.Details.Add("Température processeur non lue (ouvrir la page Matériel et capteurs avant le diagnostic).");
		goto IL_028a;
		IL_028a:
		if (gpuMaxTempC.HasValue)
		{
			double valueOrDefault3 = gpuMaxTempC.GetValueOrDefault();
			if (valueOrDefault3 > 0.0)
			{
				if (valueOrDefault3 >= 90.0)
				{
					scoreCategory.Points = Math.Max(0.0, scoreCategory.Points - 2.0);
					scoreCategory.Details.Add($"Carte graphique : {valueOrDefault3:0} °C au test de charge (−2)");
					recs.Add("La carte graphique chauffe beaucoup en charge : nettoyer ses ventilateurs et radiateurs.");
				}
				else
				{
					scoreCategory.Details.Add($"Carte graphique : {valueOrDefault3:0} °C au maximum pendant le test de charge");
				}
			}
		}
		return scoreCategory;
	}
}
