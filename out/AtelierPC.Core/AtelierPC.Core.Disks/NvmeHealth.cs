using System;

namespace AtelierPC.Core.Disks;

public sealed record NvmeHealth(int CriticalWarning, int AvailableSpare, int SpareThreshold, int PercentageUsed, long DataUnitsRead, long DataUnitsWritten, long UnsafeShutdowns, long MediaErrors, long ErrorLogEntries)
{
	public string[] Missing { get; init; } = Array.Empty<string>();

	public bool Complete
	{
		get
		{
			if (Has("critical_warning") && Has("percentage_used"))
			{
				return Has("media_errors");
			}
			return false;
		}
	}

	public double TerabytesWritten => (double)DataUnitsWritten * 512000.0 / 1000000000000.0;

	public double TerabytesRead => (double)DataUnitsRead * 512000.0 / 1000000000000.0;

	public const long DataUnitBytes = 512000L;

	public bool Has(string field)
	{
		return !Missing.Contains(field);
	}
}
