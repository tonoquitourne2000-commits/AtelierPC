using System;
using System.Diagnostics;
using System.Threading;

namespace AtelierPC.Core.Bench;

public static class RamBench
{
	public static RamBenchResult Run(IProgress<BenchProgress>? progress, CancellationToken token, int bufferMiB = 128, TimeSpan? phase = null)
	{
		TimeSpan timeSpan = phase ?? TimeSpan.FromSeconds(3L);
		progress?.Report(new BenchProgress("Mémoire : débit", 0.0));
		byte[] array = GC.AllocateUninitializedArray<byte>(bufferMiB * 1024 * 1024);
		byte[] array2 = GC.AllocateUninitializedArray<byte>(bufferMiB * 1024 * 1024);
		Random.Shared.NextBytes(array.AsSpan(0, Math.Min(array.Length, 1048576)));
		long num = 0L;
		Stopwatch stopwatch = Stopwatch.StartNew();
		while (stopwatch.Elapsed < timeSpan)
		{
			token.ThrowIfCancellationRequested();
			array.AsSpan().CopyTo(array2);
			num += array.Length;
		}
		double value = (double)num / 1000000000.0 / stopwatch.Elapsed.TotalSeconds;
		progress?.Report(new BenchProgress("Mémoire : latence", 50.0));
		int num2 = 16777216;
		int[] array3 = new int[num2];
		for (int i = 0; i < num2; i++)
		{
			array3[i] = i;
		}
		Random random = new Random(12345);
		for (int num3 = num2 - 1; num3 > 0; num3--)
		{
			int num4 = random.Next(num3);
			ref int reference = ref array3[num3];
			ref int reference2 = ref array3[num4];
			int num5 = array3[num4];
			int num6 = array3[num3];
			reference = num5;
			reference2 = num6;
		}
		int num7 = 0;
		long num8 = 0L;
		stopwatch.Restart();
		while (stopwatch.Elapsed < timeSpan)
		{
			token.ThrowIfCancellationRequested();
			for (int j = 0; j < 1000000; j++)
			{
				num7 = array3[num7];
			}
			num8 += 1000000;
		}
		double value2 = stopwatch.Elapsed.TotalMilliseconds * 1000000.0 / (double)num8;
		GC.KeepAlive(num7);
		progress?.Report(new BenchProgress("Mémoire : terminé", 100.0));
		return new RamBenchResult
		{
			Date = DateTime.Now,
			CopyGBps = Math.Round(value, 1),
			LatencyNs = Math.Round(value2, 1)
		};
	}
}
