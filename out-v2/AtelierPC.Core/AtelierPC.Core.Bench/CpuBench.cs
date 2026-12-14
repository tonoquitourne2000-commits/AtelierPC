using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AtelierPC.Core.Bench;

public static class CpuBench
{
	public const double PointDivisor = 10.0;

	public static double WorkUnit(int seed)
	{
		double num = 0.0;
		for (int i = 0; i < 40; i++)
		{
			double num2 = -1.2 + (double)i * 0.06 + (double)seed * 1E-09;
			for (int j = 0; j < 40; j++)
			{
				double num3 = -2.0 + (double)j * 0.065;
				double num4 = 0.0;
				double num5 = 0.0;
				int k;
				for (k = 0; k < 64; k++)
				{
					if (!(num4 * num4 + num5 * num5 < 4.0))
					{
						break;
					}
					double num6 = num4 * num4 - num5 * num5 + num3;
					num5 = 2.0 * num4 * num5 + num2;
					num4 = num6;
				}
				num += (double)k;
			}
		}
		ulong num7 = (ulong)(seed * -7046029254386353131L + 1);
		for (int l = 0; l < 20000; l++)
		{
			num7 ^= num7 << 13;
			num7 ^= num7 >> 7;
			num7 ^= num7 << 17;
		}
		return num + (double)(num7 & 0xFF);
	}

	public static double Measure(int threads, TimeSpan duration, CancellationToken token)
	{
		long total = 0L;
		double num = 0.0;
		Stopwatch sw = Stopwatch.StartNew();
		Task[] array2;
		Task[] array = (array2 = (from t in Enumerable.Range(0, threads)
			select Task.Factory.StartNew(() =>
			{
				long num3 = 0L;
				double num4 = 0.0;
				while (sw.Elapsed < duration && !token.IsCancellationRequested)
				{
					num4 += WorkUnit((int)(num3 + t * 1000003));
					num3++;
				}
				Interlocked.Add(ref total, num3);
				return num4;
			}, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray());
		Task.WaitAll((ReadOnlySpan<Task>)array2);
		Task<double>[] array3 = (Task<double>[])array;
		foreach (Task<double> task in array3)
		{
			num += task.Result;
		}
		token.ThrowIfCancellationRequested();
		GC.KeepAlive(num);
		return (double)total / Math.Max(0.001, sw.Elapsed.TotalSeconds);
	}

	public static CpuBenchResult Run(IProgress<BenchProgress>? progress, CancellationToken token, TimeSpan? phase = null)
	{
		TimeSpan duration = phase ?? TimeSpan.FromSeconds(8L);
		int processorCount = Environment.ProcessorCount;
		progress?.Report(new BenchProgress("Processeur : un cœur", 0.0));
		Measure(1, TimeSpan.FromMilliseconds(400L), token);
		double num = Measure(1, duration, token);
		progress?.Report(new BenchProgress($"Processeur : {processorCount} threads", 50.0));
		double num2 = Measure(processorCount, duration, token);
		progress?.Report(new BenchProgress("Processeur : terminé", 100.0));
		return new CpuBenchResult
		{
			Date = DateTime.Now,
			SingleThread = Math.Round(num / 10.0),
			MultiThread = Math.Round(num2 / 10.0),
			Threads = processorCount
		};
	}
}
