namespace AtelierPC.Core.Diagnostics;

public sealed class GpuInfo
{
	public string Name { get; set; } = string.Empty;

	public string? DriverVersion { get; set; }

	public string? DriverDate { get; set; }

	public string? Status { get; set; }

	public int ErrorCode { get; set; }
}
