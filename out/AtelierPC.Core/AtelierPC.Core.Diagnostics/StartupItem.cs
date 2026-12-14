using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using AtelierPC.Core.Config;

namespace AtelierPC.Core.Diagnostics;

public sealed class StartupItem
{
	public static readonly string[] KnownLocations = new string[5] { "HKCU_Run", "HKLM_Run", "HKLM_Run32", "User_Folder", "Common_Folder" };

	public string Location { get; set; } = string.Empty;

	public string LocationLabel { get; set; } = string.Empty;

	public string Name { get; set; } = string.Empty;

	public string Command { get; set; } = string.Empty;

	public bool Enabled { get; set; }

	public static List<StartupItem> ListFromJson(string json)
	{
		try
		{
			json = json.Trim();
			if (json.Length == 0)
			{
				return new List<StartupItem>();
			}
			if (json.StartsWith('{'))
			{
				json = "[" + json + "]";
			}
			return (JsonSerializer.Deserialize<List<StartupItem>>(json, JsonStore.Options) ?? new List<StartupItem>()).Where((StartupItem i) => KnownLocations.Contains(i.Location) && !string.IsNullOrWhiteSpace(i.Name)).ToList();
		}
		catch (JsonException)
		{
			return new List<StartupItem>();
		}
	}
}
