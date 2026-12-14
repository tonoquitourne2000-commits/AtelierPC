using System;
using System.IO;
using System.Linq;

namespace AtelierPC.Core.Execution;

public sealed class SystemTools : ISystemTools
{
	public string WindowsDir
	{
		get
		{
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
			if (folderPath == null || folderPath.Length <= 0)
			{
				return "C:\\Windows";
			}
			return folderPath;
		}
	}

	public string TempDir => Path.GetTempPath();

	public string Sys32(string exe)
	{
		string systemDirectory = Environment.SystemDirectory;
		if (!string.IsNullOrEmpty(systemDirectory))
		{
			return Path.Combine(systemDirectory, exe);
		}
		return exe;
	}

	public string? FindWinget()
	{
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		if (!string.IsNullOrEmpty(folderPath))
		{
			string text = Path.Combine(folderPath, "Microsoft", "WindowsApps", "winget.exe");
			if (File.Exists(text))
			{
				return text;
			}
		}
		string[] array = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
		foreach (string text2 in array)
		{
			try
			{
				string text3 = Path.Combine(text2.Trim(), "winget.exe");
				if (File.Exists(text3))
				{
					return text3;
				}
			}
			catch (ArgumentException)
			{
			}
		}
		try
		{
			string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
			if (Directory.Exists(path))
			{
				(string, Version) tuple = (from d in Directory.GetDirectories(path, "Microsoft.DesktopAppInstaller_*_x64__8wekyb3d8bbwe")
					select (Dir: d, Version: ParseVersion(Path.GetFileName(d))) into x
					where File.Exists(Path.Combine(x.Dir, "winget.exe"))
					orderby x.Version descending
					select x).FirstOrDefault();
				if (tuple.Item1 != null)
				{
					return Path.Combine(tuple.Item1, "winget.exe");
				}
			}
		}
		catch (Exception ex2) when ((ex2 is UnauthorizedAccessException || ex2 is IOException) ? true : false)
		{
		}
		return null;
	}

	public string? FindDefenderCli()
	{
		string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender", "MpCmdRun.exe");
		if (!File.Exists(text))
		{
			return null;
		}
		return text;
	}

	public static Version ParseVersion(string folderName)
	{
		string[] array = folderName.Split('_');
		if (array.Length <= 1 || !Version.TryParse(array[1], out Version result))
		{
			return new Version(0, 0);
		}
		return result;
	}
}
