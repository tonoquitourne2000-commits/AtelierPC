namespace AtelierPC.Core.Disks;

public sealed record ScanProgress(double Percent, long BytesRead, int Errors, int SlowBlocks, double CurrentMBps);
