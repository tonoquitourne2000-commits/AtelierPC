using System.Globalization;

namespace AtelierPC.Core.Parsing;

/// <summary>
/// Petit protocole utilisé par les scripts PowerShell d'AtelierPC pour dialoguer
/// avec l'application. Chaque message est une ligne commençant par « @@ » :
/// <code>
/// @@STEP|Recherche des mises à jour
/// @@PROGRESS|42|Téléchargement
/// @@WARN|Une mise à jour demande une interaction : ignorée
/// @@ERROR|Service indisponible
/// @@RESULT|OK|REBOOT|3 mises à jour installées
/// @@JSON|{"...":"..."}
/// </code>
/// Les autres lignes sont de la sortie ordinaire.
/// </summary>
public abstract record ScriptMessage
{
    public sealed record Step(string Text) : ScriptMessage;
    public sealed record Progress(double Percent, string? Text) : ScriptMessage;
    public sealed record Warning(string Text) : ScriptMessage;
    public sealed record Error(string Text) : ScriptMessage;
    /// <summary>Statut : OK, WARN ou FAIL.</summary>
    public sealed record Result(string Status, bool Reboot, string Text) : ScriptMessage;
    public sealed record Json(string Payload) : ScriptMessage;
    public sealed record Plain(string Text) : ScriptMessage;

    public static ScriptMessage Parse(string line)
    {
        if (!line.StartsWith("@@", StringComparison.Ordinal)) return new Plain(line);
        var body = line[2..];
        int bar = body.IndexOf('|');
        string kind = bar < 0 ? body : body[..bar];
        string rest = bar < 0 ? string.Empty : body[(bar + 1)..];
        switch (kind.ToUpperInvariant())
        {
            case "STEP": return new Step(rest);
            case "WARN": return new Warning(rest);
            case "ERROR": return new Error(rest);
            case "JSON": return new Json(rest);
            case "PROGRESS":
            {
                var p = rest.Split('|', 2);
                return double.TryParse(p[0].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
                    ? new Progress(Math.Clamp(v, 0, 100), p.Length > 1 && p[1].Length > 0 ? p[1] : null)
                    : new Plain(line);
            }
            case "RESULT":
            {
                var p = rest.Split('|', 3);
                if (p.Length < 3) return new Plain(line);
                var status = p[0].ToUpperInvariant();
                if (status is not ("OK" or "WARN" or "FAIL")) return new Plain(line);
                return new Result(status, p[1].Equals("REBOOT", StringComparison.OrdinalIgnoreCase), p[2]);
            }
            default: return new Plain(line);
        }
    }
}
