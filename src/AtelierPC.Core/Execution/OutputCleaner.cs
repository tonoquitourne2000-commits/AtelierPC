using System.Globalization;
using System.Text.RegularExpressions;

namespace AtelierPC.Core.Execution;

/// <summary>
/// Nettoie la sortie des outils en ligne de commande : barres de progression,
/// caractères d'animation, séquences de couleur, lignes vides et doublons.
/// Une instance par processus (elle mémorise la dernière ligne émise).
/// </summary>
public sealed partial class OutputCleaner
{
    private string? _last;

    [GeneratedRegex(@"\x1B\[[0-9;?]*[A-Za-z]")]
    private static partial Regex AnsiRegex();

    // Blocs et ombrages utilisés par winget / dism pour dessiner des barres.
    [GeneratedRegex(@"[▀-▟]+")]
    private static partial Regex BlockRegex();

    [GeneratedRegex(@"^[\s\-\\|/]*$")]
    private static partial Regex SpinnerOnlyRegex();

    // Progression de téléchargement winget : « 12.5 MB / 80.1 MB ».
    [GeneratedRegex(@"^[\d.,]+\s*[KMGT]?i?[Bo]\s*/\s*[\d.,]+\s*[KMGT]?i?[Bo]$", RegexOptions.IgnoreCase)]
    private static partial Regex SizeProgressRegex();

    public IEnumerable<string> Clean(string raw)
    {
        // Une ligne peut contenir plusieurs mises à jour séparées par \r : seule la dernière compte.
        string segment = raw;
        int cr = raw.LastIndexOf('\r');
        if (cr >= 0)
        {
            var parts = raw.Split('\r', StringSplitOptions.RemoveEmptyEntries);
            segment = parts.Length > 0 ? parts[^1] : string.Empty;
        }

        string text = AnsiRegex().Replace(segment, string.Empty);
        text = BlockRegex().Replace(text, " ");
        text = text.Replace("\0", string.Empty).TrimEnd();
        text = CollapseSpaces(text.Trim());

        if (text.Length == 0 || SpinnerOnlyRegex().IsMatch(text) || SizeProgressRegex().IsMatch(text)) yield break;
        if (text == _last) yield break;
        _last = text;
        yield return text;
    }

    private static string CollapseSpaces(string s)
    {
        if (!s.Contains("   ")) return s;
        return Regex.Replace(s, @" {3,}", "  ");
    }
}

/// <summary>Extraction d'un pourcentage dans une ligne de sortie (dism, sfc, winget…).</summary>
public static partial class PercentParser
{
    [GeneratedRegex(@"(\d{1,3}(?:[.,]\d+)?)\s?%")]
    private static partial Regex PercentRegex();

    [GeneratedRegex(@"\p{L}{2,}")]
    private static partial Regex WordRegex();

    /// <summary>Ligne de pure progression (« [====  42.0%  ] ») : aucun mot.</summary>
    public static bool IsBareProgress(string line) => TryParse(line) is not null && !WordRegex().IsMatch(line);

    public static double? TryParse(string line)
    {
        double? found = null;
        foreach (Match m in PercentRegex().Matches(line))
        {
            var s = m.Groups[1].Value.Replace(',', '.');
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v >= 0 && v <= 100)
                found = v;
        }
        return found;
    }
}
