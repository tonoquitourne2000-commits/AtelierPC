using System;

namespace AtelierPC.Core.Bench;

public sealed class GpuBenchResult
{
	public DateTime Date { get; set; }

	public string Adapter { get; set; } = string.Empty;

	public double Gflops { get; set; }

	public double? MaxTemperatureC { get; set; }
}
