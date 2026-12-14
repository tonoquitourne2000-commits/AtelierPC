using System;
using System.IO;
using AtelierPC.Core.Logging;

namespace AtelierPC.Core.Config;

public sealed class KitPaths
{
	public string Root { get; }

	public string ConfigDir => Path.Combine(Root, "config");

	public string SettingsFile => Path.Combine(ConfigDir, "settings.json");

	public string PreferencesFile => Path.Combine(ConfigDir, "preferences.json");

	public string DataRoot { get; }

	public bool DataOnKey => string.Equals(DataRoot, Root, StringComparison.OrdinalIgnoreCase);

	public string LogsDir => Path.Combine(DataRoot, "Journaux");

	public string ReportsDir => Path.Combine(DataRoot, "Rapports");

	public string StateDir => Path.Combine(DataRoot, "Etat");

	public KitPaths(string root, string? fallbackRoot = null)
	{
		Root = Path.GetFullPath(root);
		DataRoot = (IsWritable(Root) ? Root : Path.GetFullPath(fallbackRoot ?? Path.Combine(Path.GetTempPath(), "AtelierPC")));
		Directory.CreateDirectory(DataRoot);
	}

	public string Resolve(string relative)
	{
		if (!Path.IsPathRooted(relative))
		{
			return Path.GetFullPath(Path.Combine(Root, relative));
		}
		return relative;
	}

	public string ReportFolder(string machineName, DateTime day)
	{
		string text = Path.Combine(ReportsDir, $"{day:yyyy-MM-dd}_{FileLogSink.SafeName(machineName)}");
		Directory.CreateDirectory(text);
		return text;
	}

	public static bool IsWritable(string dir)
	{
		try
		{
			Directory.CreateDirectory(dir);
			string path = Path.Combine(dir, $".ecriture_{Guid.NewGuid():N}.tmp");
			File.WriteAllText(path, "ok");
			File.Delete(path);
			return true;
		}
		catch
		{
			return false;
		}
	}
}
