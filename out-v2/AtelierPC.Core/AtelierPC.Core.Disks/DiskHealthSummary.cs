using System;
using System.Collections.Generic;

namespace AtelierPC.Core.Disks;

public sealed class DiskHealthSummary
{
	public DateTime Date { get; set; }

	public List<DiskHealthLine> Disks { get; set; } = new List<DiskHealthLine>();
}
