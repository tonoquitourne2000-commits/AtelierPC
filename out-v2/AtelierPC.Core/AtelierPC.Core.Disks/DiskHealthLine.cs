using System.Collections.Generic;

namespace AtelierPC.Core.Disks;

public sealed class DiskHealthLine
{
	public int? Number { get; set; }

	public string Model { get; set; } = string.Empty;

	public string Media { get; set; } = string.Empty;

	public DiskHealth Health { get; set; }

	public int? LifePercent { get; set; }

	public int? TemperatureC { get; set; }

	public bool IsSystem { get; set; }

	public bool IsSsd { get; set; }

	public bool IsNvme { get; set; }

	public List<string> Reasons { get; set; } = new List<string>();
}
