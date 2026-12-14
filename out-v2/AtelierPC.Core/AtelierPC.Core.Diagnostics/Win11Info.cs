using System.Collections.Generic;
using System.Text.Json;
using AtelierPC.Core.Config;

namespace AtelierPC.Core.Diagnostics;

public sealed class Win11Info
{
	public int? Build { get; set; }

	public int? Ubr { get; set; }

	public bool? IsWindows11 { get; set; }

	public string? OsCaption { get; set; }

	public string? DisplayVersion { get; set; }

	public string? Edition { get; set; }

	public bool? Uefi { get; set; }

	public bool? SecureBootCapable { get; set; }

	public bool? SecureBootEnabled { get; set; }

	public bool? TpmPresent { get; set; }

	public string? TpmVersion { get; set; }

	public bool? TpmEnabled { get; set; }

	public string? CpuName { get; set; }

	public int? CpuCores { get; set; }

	public int? CpuMhz { get; set; }

	public bool? Cpu64 { get; set; }

	public double? RamGb { get; set; }

	public double? SystemDriveGb { get; set; }

	public double? SystemFreeGb { get; set; }

	public List<AppraiserResult> Appraiser { get; set; } = new List<AppraiserResult>();

	public int? PolicyTargetEnabled { get; set; }

	public string? PolicyProductVersion { get; set; }

	public string? PolicyTargetVersion { get; set; }

	public static Win11Info? FromJson(string json)
	{
		try
		{
			return JsonSerializer.Deserialize<Win11Info>(json, JsonStore.Options);
		}
		catch (JsonException)
		{
			return null;
		}
	}
}
