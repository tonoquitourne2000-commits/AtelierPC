namespace AtelierPC.Core.Disks;

public sealed record NvmeHealth(int CriticalWarning, int AvailableSpare, int SpareThreshold, int PercentageUsed, long DataUnitsRead, long DataUnitsWritten, long UnsafeShutdowns, long MediaErrors, long ErrorLogEntries)
{
	public double TerabytesWritten => (double)DataUnitsWritten * 512000.0 / 1000000000000.0;

	public double TerabytesRead => (double)DataUnitsRead * 512000.0 / 1000000000000.0;

	public const long DataUnitBytes = 512000L;
}
