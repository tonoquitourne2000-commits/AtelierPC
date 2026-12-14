namespace AtelierPC.Core.Bench;

public sealed class BenchResults
{
	public string MachineName { get; set; } = string.Empty;

	public CpuBenchResult? Cpu { get; set; }

	public RamBenchResult? Ram { get; set; }

	public DiskBenchResult? Disk { get; set; }

	public GpuBenchResult? Gpu { get; set; }
}
