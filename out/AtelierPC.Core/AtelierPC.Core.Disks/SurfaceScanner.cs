using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace AtelierPC.Core.Disks;

public static class SurfaceScanner
{
	public const int BlockSize = 1048576;

	public const double SlowMs = 200.0;

	public const double VerySlowMs = 1000.0;

	public const int QuickSamples = 2048;

	public const int MaxErrorsBeforeAbort = 64;

	public static IReadOnlyList<long> PlanOffsets(long diskBytes, ScanMode mode, int blockSize = 1048576)
	{
		long num = diskBytes / blockSize;
		if (num > 0 && diskBytes % blockSize != 0L)
		{
			num++;
		}
		if (num <= 0)
		{
			return Array.Empty<long>();
		}
		if (mode == ScanMode.Complete)
		{
			List<long> list = new List<long>((int)Math.Min(num, 2147483647L));
			for (long num2 = 0L; num2 < num; num2++)
			{
				list.Add(num2 * blockSize);
			}
			return list;
		}
		SortedSet<long> sortedSet = new SortedSet<long>();
		long num3 = Math.Min(64L, num);
		for (long num4 = 0L; num4 < num3; num4++)
		{
			sortedSet.Add(num4 * blockSize);
			sortedSet.Add((num - 1 - num4) * blockSize);
		}
		long num5 = Math.Min(2048L, num);
		for (long num6 = 0L; num6 < num5; num6++)
		{
			sortedSet.Add(num6 * (num / num5) * blockSize);
		}
		return sortedSet.ToList();
	}

	public static ScanResult Run(IBlockReader reader, ScanMode mode, IProgress<ScanProgress>? progress, CancellationToken token)
	{
		IReadOnlyList<long> readOnlyList = PlanOffsets(reader.Length, mode);
		ScanResult scanResult = new ScanResult
		{
			Mode = mode,
			DiskBytes = reader.Length,
			BlockSize = 1048576,
			BlocksPlanned = readOnlyList.Count
		};
		byte[] array = new byte[1048576];
		Stopwatch stopwatch = Stopwatch.StartNew();
		Stopwatch stopwatch2 = new Stopwatch();
		Stopwatch stopwatch3 = Stopwatch.StartNew();
		long num = 0L;
		for (int i = 0; i < readOnlyList.Count; i++)
		{
			if (token.IsCancellationRequested)
			{
				scanResult.Cancelled = true;
				break;
			}
			long num2 = readOnlyList[i];
			int num3 = (int)Math.Min(1048576L, reader.Length - num2);
			if (num3 <= 0)
			{
				continue;
			}
			int num4 = (int)(256.0 * (double)num2 / (double)reader.Length);
			stopwatch2.Restart();
			try
			{
				int num5 = reader.Read(array.AsSpan(0, num3), num2);
				stopwatch2.Stop();
				if (num5 != num3)
				{
					throw new IOException("Lecture incomplète.");
				}
				scanResult.BlocksRead++;
				scanResult.BytesRead += num5;
				num += num5;
			}
			catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
			{
				stopwatch2.Stop();
				scanResult.Zones[num4] = 4;
				scanResult.Errors++;
				if (scanResult.ErrorOffsets.Count < 1000)
				{
					scanResult.ErrorOffsets.Add(num2);
				}
				if (scanResult.Errors >= 64)
				{
					scanResult.AbortedTooManyErrors = true;
					break;
				}
				continue;
			}
			double totalMilliseconds = stopwatch2.Elapsed.TotalMilliseconds;
			scanResult.Zones[num4] = (byte)Math.Max(scanResult.Zones[num4], (totalMilliseconds >= 1000.0) ? 3 : ((!(totalMilliseconds >= 200.0)) ? 1 : 2));
			scanResult.MaxLatencyMs = Math.Max(scanResult.MaxLatencyMs, totalMilliseconds);
			scanResult.LatencyBuckets[(!(totalMilliseconds < 10.0)) ? ((totalMilliseconds < 50.0) ? 1 : ((totalMilliseconds < 200.0) ? 2 : ((totalMilliseconds < 1000.0) ? 3 : 4))) : 0]++;
			if (totalMilliseconds >= 1000.0)
			{
				scanResult.VerySlowBlocks++;
			}
			else if (totalMilliseconds >= 200.0)
			{
				scanResult.SlowBlocks++;
			}
			if (stopwatch3.ElapsedMilliseconds >= 500 || i == readOnlyList.Count - 1)
			{
				double currentMBps = (double)num / 1000000.0 / Math.Max(0.001, stopwatch3.Elapsed.TotalSeconds);
				progress?.Report(new ScanProgress(100.0 * (double)(i + 1) / (double)readOnlyList.Count, scanResult.BytesRead, scanResult.Errors, scanResult.SlowBlocks + scanResult.VerySlowBlocks, currentMBps));
				stopwatch3.Restart();
				num = 0L;
			}
		}
		scanResult.Duration = stopwatch.Elapsed;
		return scanResult;
	}
}
