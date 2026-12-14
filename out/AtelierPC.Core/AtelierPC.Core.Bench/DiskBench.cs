using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace AtelierPC.Core.Bench;

public static class DiskBench
{
	private const FileOptions NoBuffering = (FileOptions)536870912;

	public const string FileName = "AtelierPC_test_disque.tmp";

	public static long RequiredFreeBytes(int sizeMiB)
	{
		return 2L * (long)sizeMiB * 1024 * 1024 + 536870912;
	}

	public unsafe static DiskBenchResult Run(string directory, int sizeMiB, TimeSpan randomPhase, IProgress<BenchProgress>? progress, CancellationToken token, bool bypassCache = true)
	{
		Directory.CreateDirectory(directory);
		long availableFreeSpace = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(directory))).AvailableFreeSpace;
		if (availableFreeSpace < RequiredFreeBytes(sizeMiB))
		{
			throw new IOException($"Espace libre insuffisant : {(double)availableFreeSpace / 1000000000.0:0.0} Go disponibles, {(double)RequiredFreeBytes(sizeMiB) / 1000000000.0:0.0} Go nécessaires.");
		}
		string path = Path.Combine(directory, "AtelierPC_test_disque.tmp");
		long num = (long)sizeMiB * 1024L * 1024;
		FileOptions fileOptions = (FileOptions)(int.MinValue | ((bypassCache && OperatingSystem.IsWindows()) ? 536870912 : 0));
		byte* ptr = (byte*)NativeMemory.AlignedAlloc(1048576u, 4096u);
		try
		{
			Span<byte> buffer = new Span<byte>(ptr, 1048576);
			Random.Shared.NextBytes(buffer);
			DiskBenchResult diskBenchResult = new DiskBenchResult
			{
				Date = DateTime.Now,
				Target = directory
			};
			using (SafeFileHandle safeFileHandle = File.OpenHandle(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None, fileOptions, num))
			{
				progress?.Report(new BenchProgress("Disque : écriture séquentielle", 0.0));
				Stopwatch stopwatch = Stopwatch.StartNew();
				for (long num2 = 0L; num2 < num; num2 += 1048576)
				{
					token.ThrowIfCancellationRequested();
					RandomAccess.Write(safeFileHandle, new ReadOnlySpan<byte>(ptr, 1048576), num2);
				}
				diskBenchResult.SeqWriteMBps = Math.Round((double)num / 1000000.0 / stopwatch.Elapsed.TotalSeconds);
				progress?.Report(new BenchProgress("Disque : lecture séquentielle", 25.0));
				stopwatch.Restart();
				for (long num3 = 0L; num3 < num; num3 += 1048576)
				{
					token.ThrowIfCancellationRequested();
					RandomAccess.Read(safeFileHandle, buffer, num3);
				}
				diskBenchResult.SeqReadMBps = Math.Round((double)num / 1000000.0 / stopwatch.Elapsed.TotalSeconds);
				long blocks = num / 4096;
				progress?.Report(new BenchProgress("Disque : lecture aléatoire 4 Ko", 50.0));
				diskBenchResult.Random4kReadIops = Math.Round(RandomIops(safeFileHandle, ptr, blocks, randomPhase, write: false, token));
				progress?.Report(new BenchProgress("Disque : écriture aléatoire 4 Ko", 65.0));
				diskBenchResult.Random4kWriteIops = Math.Round(RandomIops(safeFileHandle, ptr, blocks, randomPhase, write: true, token));
			}
			progress?.Report(new BenchProgress("Disque : lecture aléatoire 4 Ko × 32", 80.0));
			diskBenchResult.Random4kReadIopsQd32 = Math.Round(ParallelReadIops(path, num / 4096, 32, randomPhase, fileOptions & (FileOptions)0x7FFFFFFF, token));
			progress?.Report(new BenchProgress("Disque : terminé", 100.0));
			return diskBenchResult;
		}
		finally
		{
			NativeMemory.AlignedFree(ptr);
			try
			{
				File.Delete(path);
			}
			catch
			{
			}
		}
	}

	private unsafe static double RandomIops(SafeFileHandle h, byte* mem, long blocks, TimeSpan duration, bool write, CancellationToken token)
	{
		Random random = new Random(42);
		long num = 0L;
		Stopwatch stopwatch = Stopwatch.StartNew();
		while (stopwatch.Elapsed < duration)
		{
			token.ThrowIfCancellationRequested();
			long fileOffset = random.NextInt64(blocks) * 4096;
			if (write)
			{
				RandomAccess.Write(h, new ReadOnlySpan<byte>(mem, 4096), fileOffset);
			}
			else
			{
				RandomAccess.Read(h, new Span<byte>(mem, 4096), fileOffset);
			}
			num++;
		}
		return (double)num / stopwatch.Elapsed.TotalSeconds;
	}

	private unsafe static double ParallelReadIops(string path, long blocks, int depth, TimeSpan duration, FileOptions options, CancellationToken token)
	{
		long ops = 0L;
		SafeFileHandle[] array = new SafeFileHandle[depth];
		try
		{
			for (int i = 0; i < depth; i++)
			{
				array[i] = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read, options, 0L);
			}
		}
		catch
		{
			SafeFileHandle[] array2 = array;
			for (int j = 0; j < array2.Length; j++)
			{
				array2[j]?.Dispose();
			}
			throw;
		}
		Stopwatch sw = Stopwatch.StartNew();
		Thread[] array3 = new Thread[depth];
		try
		{
			for (int k = 0; k < depth; k++)
			{
				SafeFileHandle h = array[k];
				int seed = 1000 + k;
				array3[k] = new Thread(() =>
				{
					byte* ptr = (byte*)NativeMemory.AlignedAlloc(4096u, 4096u);
					try
					{
						Random random = new Random(seed);
						long num = 0L;
						while (sw.Elapsed < duration && !token.IsCancellationRequested)
						{
							RandomAccess.Read(h, new Span<byte>(ptr, 4096), random.NextInt64(blocks) * 4096);
							num++;
						}
						Interlocked.Add(ref ops, num);
					}
					catch (IOException)
					{
					}
					finally
					{
						NativeMemory.AlignedFree(ptr);
					}
				})
				{
					IsBackground = true,
					Name = "AtelierPC test disque"
				};
				array3[k].Start();
			}
			Thread[] array4 = array3;
			for (int j = 0; j < array4.Length; j++)
			{
				array4[j].Join();
			}
		}
		finally
		{
			SafeFileHandle[] array2 = array;
			for (int j = 0; j < array2.Length; j++)
			{
				array2[j].Dispose();
			}
		}
		token.ThrowIfCancellationRequested();
		return (double)ops / sw.Elapsed.TotalSeconds;
	}
}
