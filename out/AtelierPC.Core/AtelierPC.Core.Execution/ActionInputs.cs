using System.Collections.Generic;
using AtelierPC.Core.Config;
using AtelierPC.Core.Diagnostics;

namespace AtelierPC.Core.Execution;

public sealed record ActionInputs
{
	public WorkshopRequest? Workshop { get; init; }

	public IReadOnlyList<SoftwareItem>? Software { get; init; }

	public OfficeRequest? Office { get; init; }

	public int? DiskNumber { get; init; }

	public string? SourceFolder { get; init; }

	public string? DestinationFolder { get; init; }

	public StartupItem? StartupItem { get; init; }

	public double? CpuTemperatureC { get; init; }

	public double? GpuTemperatureC { get; init; }

	public int? DurationMinutes { get; init; }
}
