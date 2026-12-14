using System;

namespace AtelierPC.Core.Bench;

public sealed class RamBenchResult
{
	public DateTime Date { get; set; }

	public double CopyGBps { get; set; }

	public double LatencyNs { get; set; }
}
