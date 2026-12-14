using System;
using System.IO;
using AtelierPC.Core.Config;
using AtelierPC.Core.Logging;

namespace AtelierPC.Core.State;

public sealed class StateStore
{
	private readonly KitPaths _paths;

	public StateStore(KitPaths paths)
	{
		_paths = paths;
	}

	private string FileFor(string kind, string machine)
	{
		return Path.Combine(_paths.StateDir, FileLogSink.SafeName(machine) + "_" + kind + ".json");
	}

	public string LabFile(string machine)
	{
		return FileFor("labo", machine);
	}

	public string PerformanceFile(string machine)
	{
		return FileFor("performances", machine);
	}

	public LabSnapshot? LoadLab(string machine)
	{
		return Load<LabSnapshot>(LabFile(machine));
	}

	public void SaveLab(LabSnapshot s)
	{
		JsonStore.Save(LabFile(s.MachineName), s);
	}

	public void DeleteLab(string machine)
	{
		TryDelete(LabFile(machine));
	}

	public PerformanceSnapshot? LoadPerformance(string machine)
	{
		return Load<PerformanceSnapshot>(PerformanceFile(machine));
	}

	public void SavePerformance(PerformanceSnapshot s)
	{
		JsonStore.Save(PerformanceFile(s.MachineName), s);
	}

	public void DeletePerformance(string machine)
	{
		TryDelete(PerformanceFile(machine));
	}

	private static T? Load<T>(string path) where T : class
	{
		if (!File.Exists(path))
		{
			return null;
		}
		JsonStore.LoadResult<T> loadResult = JsonStore.Load(path, () => (T)null);
		if (loadResult.Error != null)
		{
			return null;
		}
		return loadResult.Value;
	}

	private static void TryDelete(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}
}
