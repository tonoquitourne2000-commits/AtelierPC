using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using AtelierPC.Core.Config;

namespace AtelierPC.Core.Info;

public sealed class DiskInfo
{
	public int Number { get; set; }

	public string? FriendlyName { get; set; }

	public string? BusType { get; set; }

	public double SizeGb { get; set; }

	public long SizeBytes { get; set; }

	public string? SerialNumber { get; set; }

	public string? PartitionStyle { get; set; }

	public bool IsOffline { get; set; }

	public bool IsReadOnly { get; set; }

	public bool IsSystem { get; set; }

	public bool IsBoot { get; set; }

	public string? HealthStatus { get; set; }

	public string? Letters { get; set; }

	public bool IsProtectedSystemDisk
	{
		get
		{
			if (!IsSystem)
			{
				return IsBoot;
			}
			return true;
		}
	}

	public static List<DiskInfo> ListFromJson(string json)
	{
		try
		{
			json = json.Trim();
			if (json.Length == 0)
			{
				return new List<DiskInfo>();
			}
			if (json.StartsWith('{'))
			{
				json = "[" + json + "]";
			}
			return JsonSerializer.Deserialize<List<DiskInfo>>(json, JsonStore.Options) ?? new List<DiskInfo>();
		}
		catch (JsonException)
		{
			return new List<DiskInfo>();
		}
	}

	public string Describe()
	{
		return $"Disque {Number} · {FriendlyName ?? "Disque"} · {FormatSize(SizeGb)}{(string.IsNullOrWhiteSpace(BusType) ? "" : (" (" + BusType + ")"))}";
	}

	public static string FormatSize(double gb)
	{
		if (!(gb >= 1000.0))
		{
			return $"{Math.Round(gb)} Go";
		}
		return (gb / 1000.0).ToString("0.#", CultureInfo.GetCultureInfo("fr-FR")) + " To";
	}
}
