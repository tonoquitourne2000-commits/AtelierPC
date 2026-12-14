using AtelierPC.Core.Info;

namespace AtelierPC.Core.Disks;

public sealed record DiskHealthEntry(DiskInfo? Disk, SmartReport Smart, SmartEvaluation Evaluation)
{
	public string Title => ((Disk == null) ? "" : $"Disque {Disk.Number} · ") + (Smart.Model ?? Disk?.FriendlyName ?? Smart.DeviceName);
}
