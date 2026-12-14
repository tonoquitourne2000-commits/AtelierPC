using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace AtelierPC.Core.Disks;

public static class SmartParser
{
	public sealed record ScannedDevice(string Name, string Type, string? Protocol, string? InfoName);

	public static IReadOnlyList<ScannedDevice> ParseScan(string json)
	{
		List<ScannedDevice> list = new List<ScannedDevice>();
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			JsonElement value = jsonDocument.RootElement;
			if (!value.TryGetProperty("devices", out var value2) || value2.ValueKind != JsonValueKind.Array)
			{
				return list;
			}
			foreach (JsonElement item in value2.EnumerateArray())
			{
				string text = Str(item, "name");
				string text2 = Str(item, "type");
				if (!string.IsNullOrWhiteSpace(text) && !string.IsNullOrWhiteSpace(text2) && !item.TryGetProperty("open_error", out value))
				{
					list.Add(new ScannedDevice(text, text2, Str(item, "protocol"), Str(item, "info_name")));
				}
			}
		}
		catch (JsonException)
		{
		}
		return list;
	}

	public static SmartReport? ParseReport(string json, int exitStatus)
	{
		JsonDocument jsonDocument;
		try
		{
			jsonDocument = JsonDocument.Parse(json);
		}
		catch (JsonException)
		{
			return null;
		}
		using (jsonDocument)
		{
			JsonElement rootElement = jsonDocument.RootElement;
			if (rootElement.ValueKind != JsonValueKind.Object)
			{
				return null;
			}
			List<string> list = new List<string>();
			if (rootElement.TryGetProperty("smartctl", out var value) && value.TryGetProperty("messages", out var value2) && value2.ValueKind == JsonValueKind.Array)
			{
				foreach (JsonElement item in value2.EnumerateArray())
				{
					string text = Str(item, "string");
					if (text != null)
					{
						list.Add(text);
					}
				}
			}
			string deviceName = string.Empty;
			string deviceType = string.Empty;
			string protocol = string.Empty;
			if (rootElement.TryGetProperty("device", out var value3))
			{
				deviceName = Str(value3, "name") ?? string.Empty;
				deviceType = Str(value3, "type") ?? string.Empty;
				protocol = Str(value3, "protocol") ?? string.Empty;
			}
			List<SmartAttribute> list2 = new List<SmartAttribute>();
			if (rootElement.TryGetProperty("ata_smart_attributes", out var value4) && value4.TryGetProperty("table", out var value5) && value5.ValueKind == JsonValueKind.Array)
			{
				foreach (JsonElement item2 in value5.EnumerateArray())
				{
					int valueOrDefault = Int(item2, "id").GetValueOrDefault();
					if (valueOrDefault > 0)
					{
						string text2 = Str(item2, "name") ?? $"Attribut {valueOrDefault}";
						long raw = 0L;
						string rawText = string.Empty;
						if (item2.TryGetProperty("raw", out var value6))
						{
							raw = Long(value6, "value").GetValueOrDefault();
							rawText = Str(value6, "string") ?? raw.ToString(CultureInfo.InvariantCulture);
						}
						bool prefailure = item2.TryGetProperty("flags", out var value7) && value7.TryGetProperty("prefailure", out var value8) && value8.ValueKind == JsonValueKind.True;
						string text3 = Str(item2, "when_failed");
						list2.Add(new SmartAttribute(valueOrDefault, text2, SmartAttributeNames.French(valueOrDefault, text2), Int(item2, "value").GetValueOrDefault(), Int(item2, "worst").GetValueOrDefault(), Int(item2, "thresh").GetValueOrDefault(), raw, rawText, prefailure, string.IsNullOrWhiteSpace(text3) ? null : text3));
					}
				}
			}
			NvmeHealth nvmeHealth = null;
			if (rootElement.TryGetProperty("nvme_smart_health_information_log", out var nv) && nv.ValueKind == JsonValueKind.Object)
			{
				nvmeHealth = new NvmeHealth(Int(nv, "critical_warning").GetValueOrDefault(), Int(nv, "available_spare") ?? 100, Int(nv, "available_spare_threshold").GetValueOrDefault(), Int(nv, "percentage_used").GetValueOrDefault(), Long(nv, "data_units_read").GetValueOrDefault(), Long(nv, "data_units_written").GetValueOrDefault(), Long(nv, "unsafe_shutdowns").GetValueOrDefault(), Long(nv, "media_errors").GetValueOrDefault(), Long(nv, "num_err_log_entries").GetValueOrDefault())
				{
					Missing = new string[9] { "critical_warning", "available_spare", "available_spare_threshold", "percentage_used", "data_units_read", "data_units_written", "unsafe_shutdowns", "media_errors", "num_err_log_entries" }.Where((string k) =>
					{
						long? num4 = Long(nv, k);
						bool flag = ((!num4.HasValue || num4.GetValueOrDefault() < 0) ? true : false);
						bool flag2 = flag;
						if (!flag2)
						{
							bool flag3;
							switch (k)
							{
							case "critical_warning":
							case "available_spare":
							case "available_spare_threshold":
							case "percentage_used":
								flag3 = true;
								break;
							default:
								flag3 = false;
								break;
							}
							flag2 = flag3 && !Int(nv, k).HasValue;
						}
						return flag2;
					}).ToArray()
				};
			}
			bool? smartPassed;
			if (!rootElement.TryGetProperty("smart_status", out var value9) || !value9.TryGetProperty("passed", out var value10))
			{
				smartPassed = null;
			}
			else if (value10.ValueKind == JsonValueKind.True)
			{
				smartPassed = true;
			}
			else
			{
				smartPassed = ((value10.ValueKind == JsonValueKind.False) ? new bool?(false) : ((bool?)null));
			}
			int? num = (rootElement.TryGetProperty("temperature", out var value11) ? Int(value11, "current") : ((int?)null));
			long? num2 = (rootElement.TryGetProperty("power_on_time", out var value12) ? Long(value12, "hours") : ((long?)null));
			long num3 = (rootElement.TryGetProperty("user_capacity", out var value13) ? Long(value13, "bytes").GetValueOrDefault() : 0);
			if (num3 == 0L && rootElement.TryGetProperty("nvme_total_capacity", out var value14) && value14.ValueKind == JsonValueKind.Number)
			{
				num3 = value14.GetInt64();
			}
			return new SmartReport
			{
				DeviceName = deviceName,
				DeviceType = deviceType,
				Protocol = protocol,
				Model = (Str(rootElement, "model_name") ?? Str(rootElement, "model_family")),
				Serial = Str(rootElement, "serial_number"),
				Firmware = Str(rootElement, "firmware_version"),
				CapacityBytes = num3,
				RotationRate = Int(rootElement, "rotation_rate"),
				SmartPassed = smartPassed,
				TemperatureC = (num ?? (((object)nvmeHealth == null) ? ((int?)null) : Int(nv, "temperature"))),
				PowerOnHours = (num2 ?? (((object)nvmeHealth == null) ? ((long?)null) : Long(nv, "power_on_hours"))),
				PowerCycles = (Long(rootElement, "power_cycle_count") ?? (((object)nvmeHealth == null) ? ((long?)null) : Long(nv, "power_cycles"))),
				Attributes = list2,
				Nvme = nvmeHealth,
				ExitStatus = exitStatus,
				Messages = list
			};
		}
	}

	public static IReadOnlyList<string> DescribeExitStatus(int status)
	{
		List<string> list = new List<string>();
		if ((status & 1) != 0)
		{
			list.Add("Ligne de commande refusée par smartctl.");
		}
		if ((status & 2) != 0)
		{
			list.Add("Disque impossible à ouvrir (adaptateur USB non compatible SMART ?).");
		}
		if ((status & 4) != 0)
		{
			list.Add("Une commande SMART a échoué ou les données sont incohérentes.");
		}
		if ((status & 8) != 0)
		{
			list.Add("Le disque se déclare DÉFAILLANT (état SMART).");
		}
		if ((status & 0x10) != 0)
		{
			list.Add("Un attribut critique est sous son seuil de défaillance.");
		}
		if ((status & 0x20) != 0)
		{
			list.Add("Un attribut est déjà passé sous son seuil par le passé.");
		}
		if ((status & 0x40) != 0)
		{
			list.Add("Le journal d'erreurs du disque contient des erreurs.");
		}
		if ((status & 0x80) != 0)
		{
			list.Add("Le journal des autotests contient des échecs.");
		}
		return list;
	}

	public static bool IsFatal(int status)
	{
		return (status & 3) != 0;
	}

	private static string? Str(JsonElement e, string name)
	{
		if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
		{
			return null;
		}
		return value.GetString();
	}

	private static int? Int(JsonElement e, string name)
	{
		long? num = Long(e, name);
		if (num.HasValue)
		{
			return (int)Math.Clamp(num.Value, -2147483648L, 2147483647L);
		}
		return null;
	}

	private static long? Long(JsonElement e, string name)
	{
		if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number)
		{
			return null;
		}
		if (value.TryGetInt64(out var value2))
		{
			return value2;
		}
		if (!value.TryGetDouble(out var value3))
		{
			return null;
		}
		return (long)Math.Min(value3, 9.223372036854776E+18);
	}
}
