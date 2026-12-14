using System.Diagnostics;
using Microsoft.Win32.SafeHandles;

namespace AtelierPC.Core.Disks;

/// <summary>Lecture brute d'un disque ou d'un fichier, en lecture seule.</summary>
public interface IBlockReader : IDisposable
{
    long Length { get; }
    /// <summary>Lit <paramref name="buffer"/>.Length octets à <paramref name="offset"/>. Lève une IOException en cas d'erreur de lecture.</summary>
    int Read(Span<byte> buffer, long offset);
}

/// <summary>
/// Lecteur de disque physique (\\.\PhysicalDriveN) ouvert en LECTURE SEULE,
/// avec partage complet : aucune écriture n'est possible par ce handle.
/// </summary>
public sealed class PhysicalDiskReader : IBlockReader
{
    private readonly SafeFileHandle _handle;
    public long Length { get; }

    public PhysicalDiskReader(string path, long length)
    {
        _handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, FileOptions.None);
        Length = length;
    }

    public static string PathFor(int diskNumber) => $@"\\.\PhysicalDrive{diskNumber}";

    public int Read(Span<byte> buffer, long offset) => RandomAccess.Read(_handle, buffer, offset);

    public void Dispose() => _handle.Dispose();
}

public enum ScanMode
{
    /// <summary>Échantillon réparti sur toute la surface + début et fin du disque (quelques minutes).</summary>
    Rapide,
    /// <summary>Toute la surface (de quelques dizaines de minutes à plusieurs heures).</summary>
    Complete,
}

public sealed record ScanProgress(double Percent, long BytesRead, int Errors, int SlowBlocks, double CurrentMBps);

/// <summary>Résultat d'une analyse de surface.</summary>
public sealed class ScanResult
{
    public ScanMode Mode { get; init; }
    public long DiskBytes { get; init; }
    public int BlockSize { get; init; }
    public int BlocksPlanned { get; init; }
    public int BlocksRead { get; set; }
    public long BytesRead { get; set; }
    public List<long> ErrorOffsets { get; } = new();
    public int Errors { get; set; }
    public int SlowBlocks { get; set; }
    public int VerySlowBlocks { get; set; }
    /// <summary>Répartition des temps de lecture : &lt;10 ms, &lt;50, &lt;200, &lt;1000, ≥1000 ms.</summary>
    public int[] LatencyBuckets { get; } = new int[5];
    public double MaxLatencyMs { get; set; }
    public TimeSpan Duration { get; set; }
    public bool Cancelled { get; set; }
    public bool AbortedTooManyErrors { get; set; }

    public double AverageMBps => Duration.TotalSeconds > 0 ? BytesRead / 1e6 / Duration.TotalSeconds : 0;
    public double CoveragePercent => DiskBytes > 0 ? Math.Min(100, BytesRead * 100.0 / DiskBytes) : 0;

    /// <summary>Carte de la surface en 256 zones : pire résultat par zone (0 non lue, 1 rapide, 2 lente, 3 très lente, 4 erreur).</summary>
    public const int ZoneCount = 256;
    public const byte ZoneError = 4;
    public byte[] Zones { get; } = new byte[ZoneCount];

    public DiskHealth Verdict =>
        Errors > 0 ? DiskHealth.Mauvais
        : Cancelled ? DiskHealth.Inconnu
        : VerySlowBlocks > 0 || SlowBlocks > Math.Max(5, BlocksRead / 200) ? DiskHealth.Prudence
        : BlocksRead > 0 ? DiskHealth.Bon
        : DiskHealth.Inconnu;

    public string Summary
    {
        get
        {
            var mode = Mode == ScanMode.Rapide ? "Analyse rapide" : "Analyse complète";
            var basis = $"{mode} : {BytesRead / 1e9:0.0} Go lus ({CoveragePercent:0.#} % du disque) à {AverageMBps:0} Mo/s";
            if (Cancelled) basis += " — interrompue";
            if (AbortedTooManyErrors) basis += " — arrêtée (trop d'erreurs)";
            return Errors > 0
                ? $"{basis}. {Errors} zone(s) ILLISIBLE(S) : le disque se dégrade, cloner les données avant toute autre opération."
                : Cancelled ? $"{basis}. Couverture incomplète."
                : VerySlowBlocks > 0 ? $"{basis}. {VerySlowBlocks} zone(s) très lente(s) (plus d'1 s) : surface fragile, sauvegarder rapidement."
                : SlowBlocks > 0 ? $"{basis}. Aucune erreur, {SlowBlocks} zone(s) lente(s)."
                : $"{basis}. Aucune erreur de lecture.";
        }
    }
}

/// <summary>
/// Analyse de surface en LECTURE SEULE : aucune écriture, aucune réparation.
/// Une zone illisible est notée puis ignorée (pas de relecture insistante, qui fatiguerait un disque fragile).
/// </summary>
public static class SurfaceScanner
{
    public const int BlockSize = 1024 * 1024;
    public const double SlowMs = 200;
    public const double VerySlowMs = 1000;
    public const int QuickSamples = 2048;
    public const int MaxErrorsBeforeAbort = 64;

    /// <summary>Positions (alignées) à lire selon le mode.</summary>
    public static IReadOnlyList<long> PlanOffsets(long diskBytes, ScanMode mode, int blockSize = BlockSize)
    {
        long blocks = diskBytes / blockSize;
        // Dernier bloc incomplet : lu lui aussi (taille réduite).
        if (blocks > 0 && diskBytes % blockSize != 0) blocks++;
        if (blocks <= 0) return Array.Empty<long>();
        if (mode == ScanMode.Complete)
        {
            var all = new List<long>((int)Math.Min(blocks, int.MaxValue));
            for (long b = 0; b < blocks; b++) all.Add(b * blockSize);
            return all;
        }

        // Rapide : les 64 premiers et 64 derniers Mo (tables de partitions, MFT, fin du disque)
        // puis un échantillon régulier sur toute la surface.
        var set = new SortedSet<long>();
        long edge = Math.Min(64, blocks);
        for (long b = 0; b < edge; b++) { set.Add(b * blockSize); set.Add((blocks - 1 - b) * blockSize); }
        long samples = Math.Min(QuickSamples, blocks);
        for (long i = 0; i < samples; i++) set.Add(i * (blocks / samples) * blockSize);
        return set.ToList();
    }

    public static ScanResult Run(IBlockReader reader, ScanMode mode, IProgress<ScanProgress>? progress, CancellationToken token)
    {
        var offsets = PlanOffsets(reader.Length, mode);
        var result = new ScanResult { Mode = mode, DiskBytes = reader.Length, BlockSize = BlockSize, BlocksPlanned = offsets.Count };
        var buffer = new byte[BlockSize];
        var total = Stopwatch.StartNew();
        var block = new Stopwatch();
        var lastReport = Stopwatch.StartNew();
        long bytesSinceReport = 0;

        for (int i = 0; i < offsets.Count; i++)
        {
            if (token.IsCancellationRequested) { result.Cancelled = true; break; }
            long offset = offsets[i];
            int length = (int)Math.Min(BlockSize, reader.Length - offset);
            if (length <= 0) continue;

            int zone = (int)Math.Min(ScanResult.ZoneCount - 1, ScanResult.ZoneCount * (double)offset / reader.Length);
            block.Restart();
            try
            {
                int read = reader.Read(buffer.AsSpan(0, length), offset);
                block.Stop();
                if (read != length) throw new IOException("Lecture incomplète.");
                result.BlocksRead++;
                result.BytesRead += read;
                bytesSinceReport += read;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                block.Stop();
                result.Zones[zone] = ScanResult.ZoneError;
                result.Errors++;
                if (result.ErrorOffsets.Count < 1000) result.ErrorOffsets.Add(offset);
                if (result.Errors >= MaxErrorsBeforeAbort) { result.AbortedTooManyErrors = true; break; }
                continue;
            }

            double ms = block.Elapsed.TotalMilliseconds;
            result.Zones[zone] = Math.Max(result.Zones[zone], ms >= VerySlowMs ? (byte)3 : ms >= SlowMs ? (byte)2 : (byte)1);
            result.MaxLatencyMs = Math.Max(result.MaxLatencyMs, ms);
            result.LatencyBuckets[ms < 10 ? 0 : ms < 50 ? 1 : ms < SlowMs ? 2 : ms < VerySlowMs ? 3 : 4]++;
            if (ms >= VerySlowMs) result.VerySlowBlocks++;
            else if (ms >= SlowMs) result.SlowBlocks++;

            if (lastReport.ElapsedMilliseconds >= 500 || i == offsets.Count - 1)
            {
                double mbps = bytesSinceReport / 1e6 / Math.Max(0.001, lastReport.Elapsed.TotalSeconds);
                progress?.Report(new ScanProgress(100.0 * (i + 1) / offsets.Count, result.BytesRead, result.Errors, result.SlowBlocks + result.VerySlowBlocks, mbps));
                lastReport.Restart();
                bytesSinceReport = 0;
            }
        }

        result.Duration = total.Elapsed;
        return result;
    }
}
