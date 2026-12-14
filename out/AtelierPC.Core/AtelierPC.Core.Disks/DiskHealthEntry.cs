using System.Collections.Generic;
using AtelierPC.Core.Info;

namespace AtelierPC.Core.Disks;

public sealed record DiskHealthEntry(DiskInfo? Disk, SmartReport Smart, SmartEvaluation Evaluation)
{
	public string Trend { get; init; } = "";

	public bool Alert { get; init; }

	public List<DrivePoint> History { get; init; } = new List<DrivePoint>();

	public string Title => ((Disk == null) ? "" : $"Disque {Disk.Number} · ") + (Smart.Model ?? Disk?.FriendlyName ?? Smart.DeviceName);
}
