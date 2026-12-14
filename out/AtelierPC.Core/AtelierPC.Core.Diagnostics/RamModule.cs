namespace AtelierPC.Core.Diagnostics;

public sealed class RamModule
{
	public double CapacityGb { get; set; }

	public int SpeedMhz { get; set; }

	public string? Manufacturer { get; set; }

	public string? PartNumber { get; set; }

	public string? Slot { get; set; }
}
