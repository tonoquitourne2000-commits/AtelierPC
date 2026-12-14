using System.Collections.Generic;
using System.Text.Json;
using AtelierPC.Core.Config;

namespace AtelierPC.Core.Info;

public sealed class RecoveryKeyInfo
{
	public string? MountPoint { get; set; }

	public string? KeyProtectorId { get; set; }

	public string? RecoveryPassword { get; set; }

	public static List<RecoveryKeyInfo> ListFromJson(string json)
	{
		try
		{
			json = json.Trim();
			if (json.Length == 0)
			{
				return new List<RecoveryKeyInfo>();
			}
			if (json.StartsWith('{'))
			{
				json = "[" + json + "]";
			}
			return JsonSerializer.Deserialize<List<RecoveryKeyInfo>>(json, JsonStore.Options) ?? new List<RecoveryKeyInfo>();
		}
		catch (JsonException)
		{
			return new List<RecoveryKeyInfo>();
		}
	}
}
