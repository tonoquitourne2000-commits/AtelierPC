using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using AtelierPC.Core.Config;
using AtelierPC.Core.Logging;

namespace AtelierPC.Core.Bench;

/// <summary>Résultats des tests de performance d'un poste (dernier résultat de chaque test).</summary>
public sealed class BenchResults
{
    public string MachineName { get; set; } = string.Empty;
    public CpuBenchResult? Cpu { get; set; }
    public RamBenchResult? Ram { get; set; }
    public DiskBenchResult? Disk { get; set; }
    public GpuBenchResult? Gpu { get; set; }
    /// <summary>Derniers tests de stabilité (charge vérifiée) de chaque composant.</summary>
    public StabilityResult? CpuStability { get; set; }
    public StabilityResult? RamStability { get; set; }
    public StabilityResult? GpuStability { get; set; }
}

/// <summary>Résultat d'un test de stabilité pour un composant.</summary>
public sealed record StabilityResult
{
    public DateTime Date { get; init; }
    public double Minutes { get; init; }
    /// <summary>Nom de <see cref="Model.ActionStatus"/> (Reussi, ReussiAvecAvertissements, Echec, Annule).</summary>
    public string Status { get; init; } = "";
    public string Message { get; init; } = "";
    public string Detail { get; init; } = "";
    public long Errors { get; init; }
    public double? MaxTemperatureC { get; init; }
    public double? AverageTemperatureC { get; init; }
    public int Load { get; init; }
    public int Limit { get; init; }
}

public sealed class CpuBenchResult
{
    public DateTime Date { get; set; }
    /// <summary>Points AtelierPC sur un cœur (environ 1 000 pour un processeur de bureau récent).</summary>
    public double SingleThread { get; set; }
    /// <summary>Points AtelierPC sur tous les cœurs.</summary>
    public double MultiThread { get; set; }
    public int Threads { get; set; }
}

public sealed class RamBenchResult
{
    public DateTime Date { get; set; }
    /// <summary>Débit de copie mémoire, Go/s.</summary>
    public double CopyGBps { get; set; }
    /// <summary>Latence d'accès aléatoire, nanosecondes.</summary>
    public double LatencyNs { get; set; }
}

public sealed class DiskBenchResult
{
    public DateTime Date { get; set; }
    public string Target { get; set; } = string.Empty;
    public double SeqReadMBps { get; set; }
    public double SeqWriteMBps { get; set; }
    public double Random4kReadIops { get; set; }
    public double Random4kWriteIops { get; set; }
    public double Random4kReadIopsQd32 { get; set; }
}

public sealed class GpuBenchResult
{
    public DateTime Date { get; set; }
    public string Adapter { get; set; } = string.Empty;
    /// <summary>Puissance de calcul mesurée, en GFLOPS (milliards d'opérations par seconde).</summary>
    public double Gflops { get; set; }
    public double? MaxTemperatureC { get; set; }
}

/// <summary>Dernier résultat de chaque test, conservé sur la clé (Etat\&lt;PC&gt;_tests.json).</summary>
public sealed class BenchStore
{
    private readonly KitPaths _paths;
    public BenchStore(KitPaths paths) => _paths = paths;

    public string FileFor(string machine) => Path.Combine(_paths.StateDir, $"{FileLogSink.SafeName(machine)}_tests.json");

    public BenchResults Load(string machine)
    {
        var path = FileFor(machine);
        if (!File.Exists(path)) return new BenchResults { MachineName = machine };
        var r = JsonStore.Load(path, () => new BenchResults { MachineName = machine });
        return r.Value;
    }

    public void Update(string machine, Action<BenchResults> change)
    {
        var current = Load(machine);
        current.MachineName = machine;
        change(current);
        JsonStore.Save(FileFor(machine), current);
    }
}

public sealed record BenchProgress(string Step, double Percent);

/// <summary>Test du processeur : calcul de fractale (flottants) et de hachage (entiers).</summary>
public static class CpuBench
{
    public const double PointDivisor = 10;

    /// <summary>Une « unité de travail » : environ un dixième de milliseconde sur un cœur récent.</summary>
    public static double WorkUnit(int seed)
    {
        // Fractale de Mandelbrot sur une petite grille : opérations en virgule flottante.
        double sum = 0;
        for (int y = 0; y < 40; y++)
        {
            double ci = -1.2 + y * 0.06 + seed * 1e-9;
            for (int x = 0; x < 40; x++)
            {
                double cr = -2.0 + x * 0.065;
                double zr = 0, zi = 0;
                int it = 0;
                while (it < 64 && zr * zr + zi * zi < 4)
                {
                    double t = zr * zr - zi * zi + cr;
                    zi = 2 * zr * zi + ci;
                    zr = t;
                    it++;
                }
                sum += it;
            }
        }
        // Mélange d'entiers (xorshift) : opérations entières et dépendances.
        ulong h = (ulong)seed * 0x9E3779B97F4A7C15UL + 1;
        for (int i = 0; i < 20_000; i++) { h ^= h << 13; h ^= h >> 7; h ^= h << 17; }
        return sum + (h & 0xFF);
    }

    /// <summary>Exécute des unités de travail pendant <paramref name="duration"/> sur <paramref name="threads"/> threads. Renvoie des unités par seconde.</summary>
    public static double Measure(int threads, TimeSpan duration, CancellationToken token)
    {
        long total = 0;
        double sink = 0;
        var sw = Stopwatch.StartNew();
        var tasks = Enumerable.Range(0, threads).Select(t => Task.Factory.StartNew(() =>
        {
            long count = 0;
            double local = 0;
            while (sw.Elapsed < duration && !token.IsCancellationRequested)
            {
                local += WorkUnit((int)(count + t * 1_000_003));
                count++;
            }
            Interlocked.Add(ref total, count);
            return local;
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
        Task.WaitAll(tasks);
        foreach (var t in tasks) sink += t.Result;
        token.ThrowIfCancellationRequested();
        GC.KeepAlive(sink);
        return total / Math.Max(0.001, sw.Elapsed.TotalSeconds);
    }

    public static CpuBenchResult Run(IProgress<BenchProgress>? progress, CancellationToken token, TimeSpan? phase = null)
    {
        var d = phase ?? TimeSpan.FromSeconds(8);
        int threads = Environment.ProcessorCount;
        progress?.Report(new BenchProgress("Processeur : un cœur", 0));
        Measure(1, TimeSpan.FromMilliseconds(400), token); // mise en température
        double single = Measure(1, d, token);
        progress?.Report(new BenchProgress($"Processeur : {threads} threads", 50));
        double multi = Measure(threads, d, token);
        progress?.Report(new BenchProgress("Processeur : terminé", 100));
        // 1 point = 10 unités de travail par seconde : environ 1 000 points sur un cœur
        // pour un processeur de bureau récent de milieu de gamme (Core i5 12e génération).
        return new CpuBenchResult { Date = DateTime.Now, SingleThread = Math.Round(single / PointDivisor), MultiThread = Math.Round(multi / PointDivisor), Threads = threads };
    }
}

/// <summary>Test de la mémoire vive : débit de copie et latence d'accès aléatoire.</summary>
public static class RamBench
{
    public static RamBenchResult Run(IProgress<BenchProgress>? progress, CancellationToken token, int bufferMiB = 128, TimeSpan? phase = null)
    {
        var d = phase ?? TimeSpan.FromSeconds(3);
        progress?.Report(new BenchProgress("Mémoire : débit", 0));
        var src = GC.AllocateUninitializedArray<byte>(bufferMiB * 1024 * 1024);
        var dst = GC.AllocateUninitializedArray<byte>(bufferMiB * 1024 * 1024);
        Random.Shared.NextBytes(src.AsSpan(0, Math.Min(src.Length, 1 << 20)));
        long copied = 0;
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < d)
        {
            token.ThrowIfCancellationRequested();
            src.AsSpan().CopyTo(dst);
            copied += src.Length;
        }
        double gbps = copied / 1e9 / sw.Elapsed.TotalSeconds;

        progress?.Report(new BenchProgress("Mémoire : latence", 50));
        // Chaînage aléatoire (algorithme de Sattolo) : chaque lecture dépend de la précédente.
        int n = 16 * 1024 * 1024; // 64 Mo d'entiers, bien plus que les caches
        var next = new int[n];
        for (int i = 0; i < n; i++) next[i] = i;
        var rng = new Random(12345);
        for (int i = n - 1; i > 0; i--) { int j = rng.Next(i); (next[i], next[j]) = (next[j], next[i]); }
        int p = 0;
        long steps = 0;
        sw.Restart();
        while (sw.Elapsed < d)
        {
            token.ThrowIfCancellationRequested();
            for (int k = 0; k < 1_000_000; k++) p = next[p];
            steps += 1_000_000;
        }
        double ns = sw.Elapsed.TotalMilliseconds * 1e6 / steps;
        GC.KeepAlive(p);
        progress?.Report(new BenchProgress("Mémoire : terminé", 100));
        return new RamBenchResult { Date = DateTime.Now, CopyGBps = Math.Round(gbps, 1), LatencyNs = Math.Round(ns, 1) };
    }
}

/// <summary>
/// Test du disque sur un fichier temporaire (le fichier est toujours supprimé à la fin).
/// Sous Windows, le cache est contourné pour mesurer le disque et non la mémoire.
/// </summary>
public static unsafe class DiskBench
{
    private const FileOptions NoBuffering = (FileOptions)0x20000000;
    public const string FileName = "AtelierPC_test_disque.tmp";

    public static long RequiredFreeBytes(int sizeMiB) => 2L * sizeMiB * 1024 * 1024 + 512L * 1024 * 1024;

    public static DiskBenchResult Run(string directory, int sizeMiB, TimeSpan randomPhase, IProgress<BenchProgress>? progress, CancellationToken token, bool bypassCache = true)
    {
        Directory.CreateDirectory(directory);
        var free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(directory))!).AvailableFreeSpace;
        if (free < RequiredFreeBytes(sizeMiB))
            throw new IOException($"Espace libre insuffisant : {free / 1e9:0.0} Go disponibles, {RequiredFreeBytes(sizeMiB) / 1e9:0.0} Go nécessaires.");

        string path = Path.Combine(directory, FileName);
        long size = (long)sizeMiB * 1024 * 1024;
        const int big = 1024 * 1024;
        const int small = 4096;
        var options = FileOptions.WriteThrough | (bypassCache && OperatingSystem.IsWindows() ? NoBuffering : FileOptions.None);
        byte* mem = (byte*)NativeMemory.AlignedAlloc(big, 4096);
        try
        {
            var buf = new Span<byte>(mem, big);
            Random.Shared.NextBytes(buf); // données aléatoires : pas de compression par le SSD
            var result = new DiskBenchResult { Date = DateTime.Now, Target = directory };

            using (var h = File.OpenHandle(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None, options, size))
            {
                // Écriture séquentielle
                progress?.Report(new BenchProgress("Disque : écriture séquentielle", 0));
                var sw = Stopwatch.StartNew();
                for (long off = 0; off < size; off += big)
                {
                    token.ThrowIfCancellationRequested();
                    RandomAccess.Write(h, new ReadOnlySpan<byte>(mem, big), off);
                }
                result.SeqWriteMBps = Math.Round(size / 1e6 / sw.Elapsed.TotalSeconds);

                // Lecture séquentielle
                progress?.Report(new BenchProgress("Disque : lecture séquentielle", 25));
                sw.Restart();
                for (long off = 0; off < size; off += big)
                {
                    token.ThrowIfCancellationRequested();
                    RandomAccess.Read(h, buf, off);
                }
                result.SeqReadMBps = Math.Round(size / 1e6 / sw.Elapsed.TotalSeconds);

                long blocks4k = size / small;
                // Lecture aléatoire 4 Ko, une requête à la fois
                progress?.Report(new BenchProgress("Disque : lecture aléatoire 4 Ko", 50));
                result.Random4kReadIops = Math.Round(RandomIops(h, mem, blocks4k, randomPhase, write: false, token));
                // Écriture aléatoire 4 Ko
                progress?.Report(new BenchProgress("Disque : écriture aléatoire 4 Ko", 65));
                result.Random4kWriteIops = Math.Round(RandomIops(h, mem, blocks4k, randomPhase, write: true, token));
            }

            // Lecture aléatoire 4 Ko, 32 requêtes simultanées (mesure le parallélisme des SSD).
            // Un handle par fil : Windows sérialise les lectures concurrentes sur un même handle synchrone.
            progress?.Report(new BenchProgress("Disque : lecture aléatoire 4 Ko × 32", 80));
            result.Random4kReadIopsQd32 = Math.Round(ParallelReadIops(path, size / small, 32, randomPhase, options & ~FileOptions.WriteThrough, token));
            progress?.Report(new BenchProgress("Disque : terminé", 100));
            return result;
        }
        finally
        {
            NativeMemory.AlignedFree(mem);
            try { File.Delete(path); } catch { /* supprimé au prochain test */ }
        }
    }

    private static double RandomIops(SafeFileHandle h, byte* mem, long blocks, TimeSpan duration, bool write, CancellationToken token)
    {
        var rng = new Random(42);
        long ops = 0;
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < duration)
        {
            token.ThrowIfCancellationRequested();
            long off = rng.NextInt64(blocks) * 4096;
            if (write) RandomAccess.Write(h, new ReadOnlySpan<byte>(mem, 4096), off);
            else RandomAccess.Read(h, new Span<byte>(mem, 4096), off);
            ops++;
        }
        return ops / sw.Elapsed.TotalSeconds;
    }

    private static double ParallelReadIops(string path, long blocks, int depth, TimeSpan duration, FileOptions options, CancellationToken token)
    {
        long ops = 0;
        var handles = new SafeFileHandle[depth];
        try
        {
            for (int i = 0; i < depth; i++)
                handles[i] = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read, options);
        }
        catch
        {
            foreach (var x in handles) x?.Dispose();
            throw;
        }
        // Des fils dédiés (et non le pool de threads, qui démarre ses fils progressivement).
        var sw = Stopwatch.StartNew();
        var threads = new Thread[depth];
        try
        {
            for (int t = 0; t < depth; t++)
            {
                var h = handles[t];
                int seed = 1000 + t;
                threads[t] = new Thread(() =>
                {
                    byte* local = (byte*)NativeMemory.AlignedAlloc(4096, 4096);
                    try
                    {
                        var rng = new Random(seed);
                        long n = 0;
                        while (sw.Elapsed < duration && !token.IsCancellationRequested)
                        {
                            RandomAccess.Read(h, new Span<byte>(local, 4096), rng.NextInt64(blocks) * 4096);
                            n++;
                        }
                        Interlocked.Add(ref ops, n);
                    }
                    catch (IOException) { }
                    finally { NativeMemory.AlignedFree(local); }
                }) { IsBackground = true, Name = "AtelierPC test disque" };
                threads[t].Start();
            }
            foreach (var t in threads) t.Join();
        }
        finally
        {
            foreach (var x in handles) x.Dispose();
        }
        token.ThrowIfCancellationRequested();
        return ops / sw.Elapsed.TotalSeconds;
    }
}
