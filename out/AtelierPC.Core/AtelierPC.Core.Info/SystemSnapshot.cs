using System;
using System.Globalization;
using System.Text.Json;
using AtelierPC.Core.Config;

namespace AtelierPC.Core.Info;

public sealed class SystemSnapshot
{
	public string? ComputerName { get; set; }

	public string? Manufacturer { get; set; }

	public string? Model { get; set; }

	public string? SerialNumber { get; set; }

	public string? OsCaption { get; set; }

	public string? OsDisplayVersion { get; set; }

	public string? OsBuild { get; set; }

	public bool? OsActivated { get; set; }

	public string? LastBoot { get; set; }

	public string? LastUpdate { get; set; }

	public string? CpuName { get; set; }

	public int? CpuCores { get; set; }

	public int? CpuThreads { get; set; }

	public double? RamGb { get; set; }

	public string? SystemDiskModel { get; set; }

	public string? SystemDiskMedia { get; set; }

	public string? SystemDiskHealth { get; set; }

	public double? SystemDriveSizeGb { get; set; }

	public double? SystemDriveFreeGb { get; set; }

	public int? BitLockerProtection { get; set; }

	public bool? DefenderRealtime { get; set; }

	public string? DefenderSignatureDate { get; set; }

	public string? NetworkAdapter { get; set; }

	public string? IpAddress { get; set; }

	public string? Gateway { get; set; }

	public bool? InternetReachable { get; set; }

	public string? CurrentUser { get; set; }

	public string? ExplorerUser { get; set; }

	public bool? IsWindows11 { get; set; }

	public bool RunsAsDifferentUser
	{
		get
		{
			if (!string.IsNullOrWhiteSpace(CurrentUser) && !string.IsNullOrWhiteSpace(ExplorerUser))
			{
				return !string.Equals(CurrentUser, ExplorerUser, StringComparison.OrdinalIgnoreCase);
			}
			return false;
		}
	}

	public double? SystemDriveFreePercent
	{
		get
		{
			double? systemDriveSizeGb = SystemDriveSizeGb;
			if (systemDriveSizeGb.HasValue && systemDriveSizeGb.GetValueOrDefault() > 0.0)
			{
				systemDriveSizeGb = SystemDriveFreeGb;
				if (systemDriveSizeGb.HasValue)
				{
					double valueOrDefault = systemDriveSizeGb.GetValueOrDefault();
					return Math.Round(valueOrDefault / SystemDriveSizeGb.Value * 100.0);
				}
			}
			return null;
		}
	}

	public static SystemSnapshot? FromJson(string json)
	{
		try
		{
			return JsonSerializer.Deserialize<SystemSnapshot>(json, JsonStore.Options);
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public int? DaysSinceLastUpdate(DateTime today)
	{
		if (LastUpdate == null)
		{
			return null;
		}
		if (!DateTime.TryParse(LastUpdate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var result))
		{
			return null;
		}
		return Math.Max(0, (int)(today.Date - result.Date).TotalDays);
	}
}
