using System;

namespace AtelierPC.Core.Actions;

public sealed class UpgradePolicySnapshot
{
	public string MachineName { get; set; } = string.Empty;

	public DateTime Date { get; set; }

	public uint? TargetReleaseVersion { get; set; }

	public string? ProductVersion { get; set; }

	public string? TargetReleaseVersionInfo { get; set; }
}
