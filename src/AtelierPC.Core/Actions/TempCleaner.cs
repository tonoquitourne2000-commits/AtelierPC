namespace AtelierPC.Core.Actions;

/// <summary>
/// Vidage prudent d'un dossier temporaire : supprime ce qui peut l'être,
/// ignore les fichiers en cours d'utilisation, ne suit jamais les liens
/// (jonctions, liens symboliques) pour ne pas sortir du dossier.
/// </summary>
public static class TempCleaner
{
    public sealed record Outcome(long FreedBytes, int DeletedFiles, int SkippedFiles);

    /// <param name="excluded">Dossiers à ne jamais toucher (scripts et données d'AtelierPC).</param>
    public static Outcome Clean(string directory, bool simulate, CancellationToken token, IEnumerable<string>? excluded = null)
    {
        if (!Directory.Exists(directory)) return new Outcome(0, 0, 0);
        long freed = 0;
        int deleted = 0, skipped = 0;
        var ex = new HashSet<string>(
            (excluded ?? Enumerable.Empty<string>()).Where(p => !string.IsNullOrWhiteSpace(p)).Select(Normalize),
            StringComparer.OrdinalIgnoreCase);
        CleanDirectory(new DirectoryInfo(directory), isRoot: true, simulate, token, ex, ref freed, ref deleted, ref skipped);
        return new Outcome(freed, deleted, skipped);
    }

    private static string Normalize(string p) => Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    private static void CleanDirectory(DirectoryInfo dir, bool isRoot, bool simulate, CancellationToken token, HashSet<string> excluded, ref long freed, ref int deleted, ref int skipped)
    {
        if (excluded.Contains(Normalize(dir.FullName))) return;
        token.ThrowIfCancellationRequested();
        FileSystemInfo[] entries;
        try { entries = dir.GetFileSystemInfos(); }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException) { skipped++; return; }

        foreach (var entry in entries)
        {
            token.ThrowIfCancellationRequested();
            bool isLink = entry.Attributes.HasFlag(FileAttributes.ReparsePoint);
            if (entry is DirectoryInfo sub)
            {
                if (isLink)
                {
                    // Supprime le lien lui-même, jamais sa cible.
                    if (!simulate) { try { sub.Delete(false); deleted++; } catch { skipped++; } }
                    continue;
                }
                CleanDirectory(sub, isRoot: false, simulate, token, excluded, ref freed, ref deleted, ref skipped);
            }
            else if (entry is FileInfo file)
            {
                long size = isLink ? 0 : SafeLength(file);
                if (simulate) { freed += size; deleted++; continue; }
                try
                {
                    if (file.IsReadOnly) file.IsReadOnly = false;
                    file.Delete();
                    freed += size;
                    deleted++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    skipped++; // fichier utilisé par un programme ouvert
                }
            }
        }

        if (!isRoot && !simulate)
        {
            try { dir.Delete(false); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* pas vide */ }
        }
    }

    private static long SafeLength(FileInfo f)
    {
        try { return f.Length; } catch { return 0; }
    }

    public static string FormatBytes(long bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / (double)(1L << 30):0.0} Go",
        >= 1L << 20 => $"{bytes / (double)(1L << 20):0} Mo",
        >= 1L << 10 => $"{bytes / (double)(1L << 10):0} Ko",
        _ => $"{bytes} octets",
    };
}
