using System;

namespace AtelierPC.Core.State;

public sealed class LabSnapshot
{
	public string MachineName { get; set; } = string.Empty;

	public DateTime CreatedAt { get; set; }

	public string Technician { get; set; } = string.Empty;

	public uint? NoAutoMount { get; set; }

	public uint? SanPolicy { get; set; }

	public bool? TrimNtfsDisabled { get; set; }

	public bool? TrimRefsDisabled { get; set; }

	public Guid? PowerScheme { get; set; }

	public uint? StandbyAcSeconds { get; set; }

	public uint? DiskAcSeconds { get; set; }
}
