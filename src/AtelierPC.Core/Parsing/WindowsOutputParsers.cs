using System.Globalization;
using System.Text.RegularExpressions;

namespace AtelierPC.Core.Parsing;

/// <summary>
/// Analyse de la sortie des outils Windows. On s'appuie uniquement sur des éléments
/// qui ne dépendent pas de la langue (nombres, GUID, mots-clés techniques),
/// car les libellés sont traduits sur un Windows français.
/// </summary>
public static partial class WindowsOutputParsers
{
    // --- reg query ---------------------------------------------------------

    [GeneratedRegex(@"^\s*(?<name>.+?)\s{2,}(?<type>REG_[A-Z_]+)\s{2,}(?<value>.*)$", RegexOptions.Multiline)]
    private static partial Regex RegValueRegex();

    /// <summary>Valeur DWORD d'un « reg query /v Nom » (« 0x1 »), ou null si absente.</summary>
    public static uint? ParseRegDword(string output, string valueName)
    {
        foreach (Match m in RegValueRegex().Matches(output))
        {
            if (!string.Equals(m.Groups["name"].Value.Trim(), valueName, StringComparison.OrdinalIgnoreCase)) continue;
            if (m.Groups["type"].Value != "REG_DWORD") return null;
            var v = m.Groups["value"].Value.Trim();
            if (v.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
                uint.TryParse(v.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var n))
                return n;
            return null;
        }
        return null;
    }

    /// <summary>Valeur texte d'un « reg query /v Nom » (REG_SZ / REG_EXPAND_SZ), ou null.</summary>
    public static string? ParseRegString(string output, string valueName)
    {
        foreach (Match m in RegValueRegex().Matches(output))
        {
            if (!string.Equals(m.Groups["name"].Value.Trim(), valueName, StringComparison.OrdinalIgnoreCase)) continue;
            return m.Groups["type"].Value is "REG_SZ" or "REG_EXPAND_SZ" ? m.Groups["value"].Value.TrimEnd() : null;
        }
        return null;
    }

    // --- fsutil behavior query DisableDeleteNotify -------------------------

    [GeneratedRegex(@"(?<fs>NTFS|ReFS)?\s*DisableDeleteNotify\s*=\s*(?<v>\d)", RegexOptions.IgnoreCase)]
    private static partial Regex TrimRegex();

    /// <summary>
    /// Renvoie l'état « TRIM désactivé » pour NTFS et ReFS.
    /// Les anciens Windows n'affichent qu'une ligne sans système de fichiers : elle vaut pour NTFS.
    /// </summary>
    public static (bool? NtfsDisabled, bool? RefsDisabled) ParseTrim(string output)
    {
        bool? ntfs = null, refs = null;
        foreach (Match m in TrimRegex().Matches(output))
        {
            bool disabled = m.Groups["v"].Value == "1";
            var fs = m.Groups["fs"].Value;
            if (fs.Equals("ReFS", StringComparison.OrdinalIgnoreCase)) refs = disabled;
            else ntfs = disabled;
        }
        return (ntfs, refs);
    }

    // --- powercfg -----------------------------------------------------------

    [GeneratedRegex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex GuidRegex();

    /// <summary>GUID du plan actif dans « powercfg /getactivescheme ».</summary>
    public static Guid? ParseActiveScheme(string output)
    {
        var m = GuidRegex().Match(output);
        return m.Success && Guid.TryParse(m.Value, out var g) ? g : null;
    }

    [GeneratedRegex(@":\s*0x(?<v>[0-9a-fA-F]{8})\s*$", RegexOptions.Multiline)]
    private static partial Regex HexIndexRegex();

    /// <summary>
    /// Valeurs secteur (AC) et batterie (DC) d'un « powercfg /query … ».
    /// Ce sont toujours les deux dernières valeurs hexadécimales de la sortie
    /// (après minimum, maximum et incrément pour un réglage numérique).
    /// </summary>
    public static (uint Ac, uint Dc)? ParseAcDcIndices(string output)
    {
        var values = HexIndexRegex().Matches(output)
            .Select(m => uint.Parse(m.Groups["v"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture))
            .ToList();
        return values.Count >= 2 ? (values[^2], values[^1]) : null;
    }

    // --- sc query -----------------------------------------------------------

    [GeneratedRegex(@"\b(?<n>\d)\s+(?<s>STOPPED|START_PENDING|STOP_PENDING|RUNNING|CONTINUE_PENDING|PAUSE_PENDING|PAUSED)\b")]
    private static partial Regex ServiceStateRegex();

    /// <summary>True si le service est démarré, false s'il est arrêté, null si inconnu.</summary>
    public static bool? ParseServiceRunning(string output)
    {
        var m = ServiceStateRegex().Match(output);
        if (!m.Success) return null;
        return m.Groups["s"].Value switch
        {
            "RUNNING" or "START_PENDING" or "CONTINUE_PENDING" => true,
            "STOPPED" or "STOP_PENDING" => false,
            _ => null,
        };
    }

    // --- bcdedit ------------------------------------------------------------

    [GeneratedRegex(@"^\s*bootmenupolicy\s+(?<v>\w+)", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex BootMenuRegex();

    /// <summary>« Legacy » ou « Standard » ; absent = Standard (valeur par défaut de Windows 10/11).</summary>
    public static string ParseBootMenuPolicy(string output)
    {
        var m = BootMenuRegex().Match(output);
        return m.Success ? m.Groups["v"].Value : "Standard";
    }
}
