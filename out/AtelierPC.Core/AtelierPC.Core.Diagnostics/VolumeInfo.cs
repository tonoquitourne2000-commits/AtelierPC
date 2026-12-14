using System;

namespace AtelierPC.Core.Diagnostics;

public sealed class VolumeInfo
{
	public string Letter { get; set; } = string.Empty;

	public string? Label { get; set; }

	public string? FileSystem { get; set; }

	public double SizeGb { get; set; }

	public double FreeGb { get; set; }

	public string? Health { get; set; }

	public int FreePercent
	{
		get
		{
			if (!(SizeGb > 0.0))
			{
				return 0;
			}
			return (int)Math.Round(FreeGb * 100.0 / SizeGb);
		}
	}
}
