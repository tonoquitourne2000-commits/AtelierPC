using System;
using System.IO;
using AtelierPC.Core.Config;
using AtelierPC.Core.Logging;

namespace AtelierPC.Core.Bench;

public sealed class BenchStore
{
	private readonly KitPaths _paths;

	public BenchStore(KitPaths paths)
	{
		_paths = paths;
	}

	public string FileFor(string machine)
	{
		return Path.Combine(_paths.StateDir, FileLogSink.SafeName(machine) + "_tests.json");
	}

	public BenchResults Load(string machine)
	{
		string path = FileFor(machine);
		if (!File.Exists(path))
		{
			return new BenchResults
			{
				MachineName = machine
			};
		}
		return JsonStore.Load(path, () => new BenchResults
		{
			MachineName = machine
		}).Value;
	}

	public void Update(string machine, Action<BenchResults> change)
	{
		BenchResults benchResults = Load(machine);
		benchResults.MachineName = machine;
		change(benchResults);
		JsonStore.Save(FileFor(machine), benchResults);
	}
}
