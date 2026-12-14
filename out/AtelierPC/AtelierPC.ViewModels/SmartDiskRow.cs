using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AtelierPC.Core.Disks;

namespace AtelierPC.ViewModels;

public sealed class SmartDiskRow
{
	public string Title { get; }

	public string Health { get; }

	public string Kind { get; }

	public string Summary { get; }

	public string Reasons { get; }

	public string Advice { get; }

	public bool HasAdvice => !string.IsNullOrWhiteSpace(Advice);

	public string Trend { get; }

	public string[] History { get; }

	public object[] Bars { get; }

	public IReadOnlyList<SmartAttributeRow> Attributes { get; }

	public SmartDiskRow(DiskHealthEntry e)
	{
		Trend = e.Trend;
		History = (from x in e.History.AsEnumerable().Reverse()
			select x.Describe()).ToArray();
		object[] array = e.History.TakeLast(48).Select((DrivePoint x) =>
		{
			int? celsius = x.Celsius;
			int height;
			if (celsius.HasValue)
			{
				int valueOrDefault3 = celsius.GetValueOrDefault();
				height = Math.Clamp(valueOrDefault3, 1, 100);
			}
			else
			{
				height = 0;
			}
			return new
			{
				Height = height,
				Hint = x.Describe()
			};
		}).ToArray();
		Bars = array;
		Title = e.Title;
		SmartReport smart = e.Smart;
		CultureInfo cultureInfo = CultureInfo.GetCultureInfo("fr-FR");
		Health = e.Evaluation.HealthLabel;
		Kind = e.Evaluation.Health switch
		{
			DiskHealth.Bon => "ok", 
			DiskHealth.Prudence => "warn", 
			DiskHealth.Mauvais => "error", 
			_ => "info", 
		};
		List<string> list = new List<string> { smart.MediaLabel };
		int? lifePercent = e.Evaluation.LifePercent;
		if (lifePercent.HasValue)
		{
			int valueOrDefault = lifePercent.GetValueOrDefault();
			list.Add($"durée de vie {valueOrDefault} %");
		}
		lifePercent = smart.TemperatureC;
		if (lifePercent.HasValue)
		{
			int valueOrDefault2 = lifePercent.GetValueOrDefault();
			list.Add($"{valueOrDefault2} °C");
		}
		long? powerOnHours = smart.PowerOnHours;
		if (powerOnHours.HasValue)
		{
			list.Add(powerOnHours.GetValueOrDefault().ToString("N0", cultureInfo) + " h d'utilisation");
		}
		double? terabytesWritten = e.Evaluation.TerabytesWritten;
		if (terabytesWritten.HasValue)
		{
			list.Add(terabytesWritten.GetValueOrDefault().ToString("0.0", cultureInfo) + " To écrits");
		}
		Summary = string.Join(" · ", list);
		Reasons = ((e.Evaluation.Reasons.Count != 0) ? string.Join("\n", e.Evaluation.Reasons) : ((e.Evaluation.Health == DiskHealth.Inconnu) ? "Non disponible" : "Aucune anomalie SMART signalée."));
		Advice = string.Join(" ", e.Evaluation.Advice);
		Attributes = smart.Attributes.Select((SmartAttribute a) =>
		{
			string id = a.Id.ToString(CultureInfo.InvariantCulture);
			string frenchName = a.FrenchName;
			string value = a.Value.ToString(CultureInfo.InvariantCulture);
			string worst = a.Worst.ToString(CultureInfo.InvariantCulture);
			string threshold = a.Threshold.ToString(CultureInfo.InvariantCulture);
			string rawText = a.RawText;
			string kind;
			if (a.BelowThreshold)
			{
				kind = "error";
			}
			else
			{
				int id2 = a.Id;
				bool flag = ((id2 == 5 || (uint)(id2 - 197) <= 1u) ? true : false);
				kind = ((flag && a.Raw > 0) ? "warn" : "text");
			}
			return new SmartAttributeRow(id, frenchName, value, worst, threshold, rawText, kind);
		}).ToList();
		NvmeHealth nvme = smart.Nvme;
		if ((object)nvme != null)
		{
			Attributes = new List<SmartAttributeRow>
			{
				nvme.Has("critical_warning") ? new SmartAttributeRow("—", "Avertissement critique", (nvme.CriticalWarning == 0) ? "Aucun" : SmartEvaluator.DescribeCriticalWarning(nvme.CriticalWarning), "", "", "", (nvme.CriticalWarning == 0) ? "text" : "error") : new SmartAttributeRow("—", "Avertissement critique", "Non disponible", "", "", "", "text"),
				(nvme.Has("available_spare") && nvme.Has("available_spare_threshold")) ? new SmartAttributeRow("—", "Réserve disponible", $"{nvme.AvailableSpare} %", "", $"{nvme.SpareThreshold} %", "", (nvme.AvailableSpare < nvme.SpareThreshold) ? "error" : "text") : new SmartAttributeRow("—", "Réserve disponible", "Non disponible", "", "", "", "text"),
				nvme.Has("percentage_used") ? new SmartAttributeRow("—", "Usure", $"{nvme.PercentageUsed} %", "", "", "", (nvme.PercentageUsed >= 90) ? "warn" : "text") : new SmartAttributeRow("—", "Usure", "Non disponible", "", "", "", "text"),
				nvme.Has("media_errors") ? new SmartAttributeRow("—", "Erreurs de données", nvme.MediaErrors.ToString("N0", cultureInfo), "", "", "", (nvme.MediaErrors > 0) ? "warn" : "text") : new SmartAttributeRow("—", "Erreurs de données", "Non disponible", "", "", "", "text"),
				nvme.Has("unsafe_shutdowns") ? new SmartAttributeRow("—", "Arrêts brutaux", nvme.UnsafeShutdowns.ToString("N0", cultureInfo), "", "", "", "text") : new SmartAttributeRow("—", "Arrêts brutaux", "Non disponible", "", "", "", "text"),
				nvme.Has("data_units_written") ? new SmartAttributeRow("—", "Données écrites", nvme.TerabytesWritten.ToString("0.0", cultureInfo) + " To", "", "", "", "text") : new SmartAttributeRow("—", "Données écrites", "Non disponible", "", "", "", "text"),
				nvme.Has("data_units_read") ? new SmartAttributeRow("—", "Données lues", nvme.TerabytesRead.ToString("0.0", cultureInfo) + " To", "", "", "", "text") : new SmartAttributeRow("—", "Données lues", "Non disponible", "", "", "", "text")
			};
		}
	}
}
