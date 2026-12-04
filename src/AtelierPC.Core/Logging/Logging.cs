using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AtelierPC.Core.Model;

namespace AtelierPC.Core.Logging;

public enum LogLevel
{
    Info,
    Ok,
    Warn,
    Error,
    Command,
    Output,
    Start,
    End,
}

public sealed record LogEntry(DateTime Time, string Technician, LogLevel Level, string Action, string Message)
{
    public static string LevelLabel(LogLevel l) => l switch
    {
        LogLevel.Ok => "OK",
        LogLevel.Warn => "AVERT",
        LogLevel.Error => "ERREUR",
        LogLevel.Command => "CMD",
        LogLevel.Output => "SORTIE",
        LogLevel.Start => "DEBUT",
        LogLevel.End => "FIN",
        _ => "INFO",
    };

    public static LogLevel? ParseLevel(string s) => s.Trim() switch
    {
        "OK" => LogLevel.Ok,
        "AVERT" => LogLevel.Warn,
        "ERREUR" => LogLevel.Error,
        "CMD" => LogLevel.Command,
        "SORTIE" => LogLevel.Output,
        "DEBUT" => LogLevel.Start,
        "FIN" => LogLevel.End,
        "INFO" => LogLevel.Info,
        _ => null,
    };

    /// <summary>Ligne du fichier journal : « 2026-12-04 14:32:05 | Alex | INFO   | Action | message ».</summary>
    public string ToFileLine() =>
        $"{Time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} | {Sanitize(Technician)} | {LevelLabel(Level),-6} | {Sanitize(Action)} | {Message.Replace("\r", " ").Replace("\n", " ")}";

    private static string Sanitize(string s) => s.Replace("|", "/").Replace("\r", " ").Replace("\n", " ").Trim();

    public static LogEntry? TryParse(string line)
    {
        var parts = line.Split(" | ", 5);
        if (parts.Length < 5) return null;
        if (!DateTime.TryParseExact(parts[0], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) return null;
        var level = ParseLevel(parts[2]);
        if (level is null) return null;
        return new LogEntry(t, parts[1].Trim(), level.Value, parts[3].Trim(), parts[4]);
    }

    /// <summary>Message de fin d'action : « [Réussi] … ».</summary>
    public static string EndMessage(ActionResult r) => $"[{StatusLabel(r.Status)}] {r.Message}{(r.RebootRequired ? " (redémarrage nécessaire)" : string.Empty)}";

    public static string StatusLabel(ActionStatus s) => s switch
    {
        ActionStatus.Reussi => "Réussi",
        ActionStatus.ReussiAvecAvertissements => "Avertissements",
        ActionStatus.Echec => "Échec",
        _ => "Annulé",
    };

    public static ActionStatus? ParseEndStatus(string message)
    {
        if (message.StartsWith("[Réussi]", StringComparison.Ordinal)) return ActionStatus.Reussi;
        if (message.StartsWith("[Avertissements]", StringComparison.Ordinal)) return ActionStatus.ReussiAvecAvertissements;
        if (message.StartsWith("[Échec]", StringComparison.Ordinal)) return ActionStatus.Echec;
        if (message.StartsWith("[Annulé]", StringComparison.Ordinal)) return ActionStatus.Annule;
        return null;
    }
}

/// <summary>
/// Masquage des secrets. Filet de sécurité : les clés ne doivent de toute façon
/// jamais être transmises au journal, mais tout texte journalisé passe par ici.
/// </summary>
public static partial class Redactor
{
    private static readonly object Gate = new();
    private static readonly List<string> Secrets = new();

    // Clé produit Microsoft : 5 groupes de 5 caractères.
    [GeneratedRegex(@"\b[A-Za-z0-9]{5}(?:-[A-Za-z0-9]{5}){4}\b")]
    private static partial Regex ProductKeyRegex();

    // Mot de passe de récupération BitLocker : 8 groupes de 6 chiffres.
    [GeneratedRegex(@"\b\d{6}(?:-\d{6}){7}\b")]
    private static partial Regex RecoveryPasswordRegex();

    public const string Mask = "*****";

    /// <summary>Enregistre un secret connu pour qu'il soit masqué partout, même sans tirets.</summary>
    public static void RegisterSecret(string secret)
    {
        if (string.IsNullOrWhiteSpace(secret) || secret.Length < 6) return;
        lock (Gate)
        {
            Secrets.Add(secret);
            var compact = secret.Replace("-", string.Empty);
            if (compact != secret && compact.Length >= 6) Secrets.Add(compact);
        }
    }

    public static void ForgetSecret(string secret)
    {
        lock (Gate)
        {
            Secrets.Remove(secret);
            Secrets.Remove(secret.Replace("-", string.Empty));
        }
    }

    public static string Apply(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        string result = text;
        lock (Gate)
        {
            foreach (var s in Secrets)
                result = result.Replace(s, Mask, StringComparison.OrdinalIgnoreCase);
        }
        result = ProductKeyRegex().Replace(result, Mask);
        result = RecoveryPasswordRegex().Replace(result, Mask);
        return result;
    }
}

public interface ILogSink
{
    void Write(LogEntry entry);
}

/// <summary>Journal texte sur la clé : un fichier par jour et par poste.</summary>
public sealed class FileLogSink : ILogSink
{
    private readonly object _gate = new();
    public string FilePath { get; }

    public FileLogSink(string directory, string machineName, DateTime day)
    {
        Directory.CreateDirectory(directory);
        FilePath = Path.Combine(directory, FileNameFor(machineName, day));
    }

    public static string FileNameFor(string machineName, DateTime day) =>
        $"{day:yyyy-MM-dd}_{SafeName(machineName)}.log";

    public static string SafeName(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s) sb.Append(char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_');
        return sb.Length == 0 ? "PC" : sb.ToString();
    }

    public void Write(LogEntry entry)
    {
        lock (_gate)
        {
            try
            {
                File.AppendAllText(FilePath, entry.ToFileLine() + Environment.NewLine, new UTF8Encoding(false));
            }
            catch (IOException) { /* clé retirée ou pleine : l'affichage continue */ }
            catch (UnauthorizedAccessException) { }
        }
    }
}

/// <summary>Point d'entrée unique du journal : masque les secrets puis distribue aux récepteurs.</summary>
public sealed class AppLogger
{
    private readonly List<ILogSink> _sinks = new();
    private readonly object _gate = new();

    public string Technician { get; set; } = "Technicien";

    /// <summary>Évènement déclenché pour chaque entrée (depuis n'importe quel thread).</summary>
    public event Action<LogEntry>? EntryWritten;

    public void AddSink(ILogSink sink)
    {
        lock (_gate) _sinks.Add(sink);
    }

    public void Write(LogLevel level, string action, string message)
    {
        var entry = new LogEntry(DateTime.Now, Technician, level, Redactor.Apply(action), Redactor.Apply(message));
        ILogSink[] sinks;
        lock (_gate) sinks = _sinks.ToArray();
        foreach (var s in sinks) s.Write(entry);
        EntryWritten?.Invoke(entry);
    }
}
