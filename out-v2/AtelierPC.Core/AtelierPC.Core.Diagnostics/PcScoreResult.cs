using System;
using System.Collections.Generic;

namespace AtelierPC.Core.Diagnostics;

public sealed class PcScoreResult
{
	public DateTime Date { get; set; }

	public string MachineName { get; set; } = string.Empty;

	public int Total { get; set; }

	public string Grade { get; set; } = string.Empty;

	public string Comment { get; set; } = string.Empty;

	public List<ScoreCategory> Categories { get; set; } = new List<ScoreCategory>();

	public List<string> Recommendations { get; set; } = new List<string>();

	public bool UsedBenchmarks { get; set; }
}
