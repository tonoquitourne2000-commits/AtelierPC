using System;

namespace AtelierPC.Core.State;

public sealed class PerformanceSnapshot
{
	public string MachineName { get; set; } = string.Empty;

	public DateTime CreatedAt { get; set; }

	public Guid? PowerScheme { get; set; }

	public uint? StandbyAcSeconds { get; set; }

	public uint? DiskAcSeconds { get; set; }
}
