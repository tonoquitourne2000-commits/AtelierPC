using System;

namespace AtelierPC.Core.Bench;

public sealed class CpuBenchResult
{
	public DateTime Date { get; set; }

	public double SingleThread { get; set; }

	public double MultiThread { get; set; }

	public int Threads { get; set; }
}
