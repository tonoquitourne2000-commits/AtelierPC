using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using AtelierPC.Core.Config;

namespace AtelierPC.Core.Diagnostics;

public sealed class DiagnosticData
{
	public string? OsCaption { get; set; }

	public int? OsBuild { get; set; }

	public int? OsUbr { get; set; }

	public string? OsDisplayVersion { get; set; }

	public bool? IsWindows11 { get; set; }

	public string? InstallDate { get; set; }

	public double? UptimeHours { get; set; }

	public string? Manufacturer { get; set; }

	public string? Model { get; set; }

	public double? RamGb { get; set; }

	public bool? IsLaptop { get; set; }

	public bool? Activated { get; set; }

	public string? LastUpdate { get; set; }

	public string? PowerPlan { get; set; }

	public bool? PendingReboot { get; set; }

	public bool? Uefi { get; set; }

	public bool? SecureBoot { get; set; }

	public bool? TpmPresent { get; set; }

	public string? TpmVersion { get; set; }

	public bool? DefenderRealtime { get; set; }

	public int? DefenderSignatureAgeDays { get; set; }

	public List<AntivirusInfo> OtherAntivirus { get; set; } = new List<AntivirusInfo>();

	public List<string>? FirewallOff { get; set; }

	public bool? UacEnabled { get; set; }

	public int? BitLockerProtection { get; set; }

	public bool? OemKeyPresent { get; set; }

	public string? CpuName { get; set; }

	public int? CpuCores { get; set; }

	public int? CpuThreads { get; set; }

	public int? CpuMaxMhz { get; set; }

	public List<RamModule> RamModules { get; set; } = new List<RamModule>();

	public int? RamSlots { get; set; }

	public List<GpuInfo> Gpus { get; set; } = new List<GpuInfo>();

	public List<VolumeInfo> Volumes { get; set; } = new List<VolumeInfo>();

	public string? SystemDrive { get; set; }

	public bool? BatteryPresent { get; set; }

	public long? BatteryDesignMwh { get; set; }

	public long? BatteryFullMwh { get; set; }

	public int? BatteryCycles { get; set; }

	public int? BatteryChargePercent { get; set; }

	public List<DeviceError> DevicesInError { get; set; } = new List<DeviceError>();

	public int? Crashes30d { get; set; }

	public int? UnexpectedShutdowns30d { get; set; }

	public int? WheaErrors30d { get; set; }

	public int? DiskErrors30d { get; set; }

	public int? AppCrashes30d { get; set; }

	public int? StartupCount { get; set; }

	public long? TempMb { get; set; }

	public bool? Internet { get; set; }

	public int? BatteryHealthPercent
	{
		get
		{
			if (BatteryPresent == true)
			{
				long? batteryDesignMwh = BatteryDesignMwh;
				if (batteryDesignMwh.HasValue && batteryDesignMwh.GetValueOrDefault() > 0)
				{
					batteryDesignMwh = BatteryFullMwh;
					if (batteryDesignMwh.HasValue && batteryDesignMwh.GetValueOrDefault() > 0)
					{
						return (int)Math.Clamp(Math.Round((double)BatteryFullMwh.Value * 100.0 / (double)BatteryDesignMwh.Value), 0.0, 100.0);
					}
				}
			}
			return null;
		}
	}

	public VolumeInfo? SystemVolume => Volumes.FirstOrDefault((VolumeInfo v) => string.Equals(v.Letter, SystemDrive, StringComparison.OrdinalIgnoreCase)) ?? Volumes.FirstOrDefault();

	public bool HasActiveAntivirus
	{
		get
		{
			if (DefenderRealtime != true)
			{
				return OtherAntivirus.Any((AntivirusInfo a) => a.Enabled);
			}
			return true;
		}
	}

	public int? DaysSinceLastUpdate(DateTime today)
	{
		if (LastUpdate == null || !DateTime.TryParse(LastUpdate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var result))
		{
			return null;
		}
		return Math.Max(0, (int)(today.Date - result.Date).TotalDays);
	}

	public static DiagnosticData? FromJson(string json)
	{
		try
		{
			return JsonSerializer.Deserialize<DiagnosticData>(json, JsonStore.Options);
		}
		catch (JsonException)
		{
			return null;
		}
	}
}
