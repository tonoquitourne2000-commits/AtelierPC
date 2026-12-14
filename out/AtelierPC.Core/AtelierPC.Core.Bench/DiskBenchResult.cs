using System;

namespace AtelierPC.Core.Bench;

public sealed class DiskBenchResult
{
	public DateTime Date { get; set; }

	public string Target { get; set; } = string.Empty;

	public double SeqReadMBps { get; set; }

	public double SeqWriteMBps { get; set; }

	public double Random4kReadIops { get; set; }

	public double Random4kWriteIops { get; set; }

	public double Random4kReadIopsQd32 { get; set; }
}
