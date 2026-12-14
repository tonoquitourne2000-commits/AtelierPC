using System.Collections.Generic;
using AtelierPC.Core.Info;

namespace AtelierPC.ViewModels;

public sealed class DiskRow
{
	public DiskInfo Info { get; }

	public string Title => Info.Describe();

	public string Details { get; }

	public string Status { get; }

	public string StatusKind { get; }

	public bool CanAct => !Info.IsProtectedSystemDisk;

	public int Number => Info.Number;

	public string? SmartHealth { get; init; }

	public string SmartKind { get; init; } = "info";

	public bool HasSmart => SmartHealth != null;

	public DiskRow(DiskInfo info)
	{
		Info = info;
		List<string> list = new List<string>();
		if (!string.IsNullOrWhiteSpace(info.PartitionStyle) && info.PartitionStyle != "RAW")
		{
			list.Add(info.PartitionStyle);
		}
		if (info.PartitionStyle == "RAW")
		{
			list.Add("non initialisé (RAW) : ne pas initialiser !");
		}
		list.Add(string.IsNullOrWhiteSpace(info.Letters) ? "aucune lettre" : ("lettres " + info.Letters));
		if (!string.IsNullOrWhiteSpace(info.HealthStatus) && info.HealthStatus != "Healthy")
		{
			list.Add("état " + info.HealthStatus);
		}
		Details = (info.IsProtectedSystemDisk ? "Disque de Windows : protégé, aucune action possible." : string.Join(" · ", list));
		if (info.IsProtectedSystemDisk)
		{
			Status = "Système";
			StatusKind = "muted";
		}
		else if (info.IsOffline)
		{
			Status = (info.IsReadOnly ? "Hors ligne · lecture seule" : "Hors ligne · protégé");
			StatusKind = "warn";
		}
		else if (info.IsReadOnly)
		{
			Status = "En ligne · lecture seule";
			StatusKind = "ok";
		}
		else
		{
			Status = "En ligne · écriture possible";
			StatusKind = "warn";
		}
	}
}
