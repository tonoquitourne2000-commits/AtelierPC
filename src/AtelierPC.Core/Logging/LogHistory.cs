using System.Text;
using AtelierPC.Core.Model;

namespace AtelierPC.Core.Logging;

/// <summary>Relecture des journaux de la clé (historique d'un poste, liste des fichiers).</summary>
public static class LogHistory
{
    public sealed record RecentAction(DateTime Time, string Technician, string Action, ActionStatus Status, string Message);

    public sealed record LogFileInfo(string Path, string FileName, DateTime Day, string Machine, long Size);

    public static IReadOnlyList<LogFileInfo> ListFiles(string logsDir)
    {
        if (!Directory.Exists(logsDir)) return Array.Empty<LogFileInfo>();
        var list = new List<LogFileInfo>();
        foreach (var f in Directory.EnumerateFiles(logsDir, "*.log"))
        {
            var name = Path.GetFileNameWithoutExtension(f);
            int sep = name.IndexOf('_');
            if (sep != 10 || !DateTime.TryParseExact(name[..10], "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var day)) continue;
            long size = 0;
            try { size = new FileInfo(f).Length; } catch { }
            list.Add(new LogFileInfo(f, Path.GetFileName(f), day, name[(sep + 1)..], size));
        }
        return list.OrderByDescending(l => l.Day).ThenBy(l => l.Machine).ToList();
    }

    /// <summary>Dernières actions terminées sur ce poste, les plus récentes d'abord.</summary>
    public static IReadOnlyList<RecentAction> ReadRecent(string logsDir, string machineName, int max)
    {
        var safe = FileLogSink.SafeName(machineName);
        var result = new List<RecentAction>();
        foreach (var file in ListFiles(logsDir).Where(f => f.Machine.Equals(safe, StringComparison.OrdinalIgnoreCase)))
        {
            foreach (var line in ReadLinesShared(file.Path).Reverse())
            {
                var e = LogEntry.TryParse(line);
                if (e is null || e.Level != LogLevel.End) continue;
                var status = LogEntry.ParseEndStatus(e.Message);
                if (status is null) continue;
                var msg = e.Message[(e.Message.IndexOf(']') + 1)..].Trim();
                result.Add(new RecentAction(e.Time, e.Technician, e.Action, status.Value, msg));
                if (result.Count >= max) return result;
            }
        }
        return result;
    }

    /// <summary>Lit un fichier même s'il est ouvert en écriture.</summary>
    public static IReadOnlyList<string> ReadLinesShared(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(fs, Encoding.UTF8);
            var lines = new List<string>();
            string? l;
            while ((l = reader.ReadLine()) is not null) lines.Add(l);
            return lines;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Array.Empty<string>();
        }
    }
}
