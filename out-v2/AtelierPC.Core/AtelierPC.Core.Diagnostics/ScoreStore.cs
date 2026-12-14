using System.IO;
using AtelierPC.Core.Config;
using AtelierPC.Core.Logging;

namespace AtelierPC.Core.Diagnostics;

public sealed class ScoreStore
{
	private readonly KitPaths _paths;

	public ScoreStore(KitPaths paths)
	{
		_paths = paths;
	}

	public string FileFor(string machine)
	{
		return Path.Combine(_paths.StateDir, FileLogSink.SafeName(machine) + "_note.json");
	}

	public PcScoreResult? Load(string machine)
	{
		string path = FileFor(machine);
		if (!File.Exists(path))
		{
			return null;
		}
		JsonStore.LoadResult<PcScoreResult> loadResult = JsonStore.Load(path, () => (PcScoreResult)null);
		if (loadResult.Error != null)
		{
			return null;
		}
		return loadResult.Value;
	}

	public void Save(PcScoreResult s)
	{
		JsonStore.Save(FileFor(s.MachineName), s);
	}
}
