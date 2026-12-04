using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AtelierPC.Core.Config;

/// <summary>
/// Emplacements sur la clé USB, relatifs au dossier de l'exécutable :
/// la lettre du lecteur n'a aucune importance.
/// </summary>
public sealed class KitPaths
{
    public string Root { get; }
    public string ConfigDir => Path.Combine(Root, "config");
    public string SettingsFile => Path.Combine(ConfigDir, "settings.json");
    public string PreferencesFile => Path.Combine(ConfigDir, "preferences.json");

    /// <summary>Dossier inscriptible pour journaux, rapports et états (la clé, ou %TEMP% si elle est protégée).</summary>
    public string DataRoot { get; }
    public bool DataOnKey => string.Equals(DataRoot, Root, StringComparison.OrdinalIgnoreCase);
    public string LogsDir => Path.Combine(DataRoot, "Journaux");
    public string ReportsDir => Path.Combine(DataRoot, "Rapports");
    public string StateDir => Path.Combine(DataRoot, "Etat");

    public KitPaths(string root, string? fallbackRoot = null)
    {
        Root = Path.GetFullPath(root);
        DataRoot = IsWritable(Root) ? Root : Path.GetFullPath(fallbackRoot ?? Path.Combine(Path.GetTempPath(), "AtelierPC"));
        Directory.CreateDirectory(DataRoot);
    }

    public string Resolve(string relative) =>
        Path.IsPathRooted(relative) ? relative : Path.GetFullPath(Path.Combine(Root, relative));

    public string ReportFolder(string machineName, DateTime day)
    {
        var dir = Path.Combine(ReportsDir, $"{day:yyyy-MM-dd}_{Logging.FileLogSink.SafeName(machineName)}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static bool IsWritable(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            var probe = Path.Combine(dir, $".ecriture_{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }
}

public sealed class SoftwareItem
{
    public string Name { get; set; } = string.Empty;
    public string WingetId { get; set; } = string.Empty;
    /// <summary>Coché par défaut et inclus dans la « Préparation standard ».</summary>
    public bool Default { get; set; } = true;
}

public sealed class OfficeProduct
{
    public string Label { get; set; } = string.Empty;
    public string ProductId { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
}

public sealed class OfficeSettings
{
    public string SetupPath { get; set; } = @"OfficeODT\setup.exe";
    public string Architecture { get; set; } = "64";
    public string Language { get; set; } = "fr-fr";
    public List<OfficeProduct> Products { get; set; } = new();
}

public sealed class BrandSettings
{
    public string AppName { get; set; } = "AtelierPC";
    public string Company { get; set; } = "FH Informatique 54";
}

/// <summary>Contenu de config/settings.json, commun à tous les techniciens.</summary>
public sealed class AppSettings
{
    public BrandSettings Brand { get; set; } = new();
    public List<SoftwareItem> Software { get; set; } = new();
    public OfficeSettings Office { get; set; } = new();

    public static AppSettings CreateDefault() => new()
    {
        Software =
        {
            new SoftwareItem { Name = "Mozilla Firefox", WingetId = "Mozilla.Firefox" },
            new SoftwareItem { Name = "VLC media player", WingetId = "VideoLAN.VLC" },
            new SoftwareItem { Name = "7-Zip", WingetId = "7zip.7zip" },
        },
        Office = new OfficeSettings
        {
            Products =
            {
                new OfficeProduct { Label = "Office LTSC Professionnel Plus 2024 (volume)", ProductId = "ProPlus2024Volume", Channel = "PerpetualVL2024" },
                new OfficeProduct { Label = "Office LTSC Standard 2024 (volume)", ProductId = "Standard2024Volume", Channel = "PerpetualVL2024" },
            },
        },
    };

    /// <summary>Corrige les valeurs manquantes ou invalides après lecture.</summary>
    public List<string> Normalize()
    {
        var problems = new List<string>();
        Brand ??= new BrandSettings();
        Software ??= new List<SoftwareItem>();
        Office ??= new OfficeSettings();
        Office.Products ??= new List<OfficeProduct>();

        int before = Software.Count;
        Software = Software
            .Where(s => s is not null && !string.IsNullOrWhiteSpace(s.Name) && IsValidWingetId(s.WingetId))
            .GroupBy(s => s.WingetId, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
            .ToList();
        if (Software.Count != before) problems.Add("Certains logiciels du catalogue étaient incomplets, invalides ou en double : ils ont été ignorés.");

        before = Office.Products.Count;
        Office.Products = Office.Products
            .Where(p => p is not null && !string.IsNullOrWhiteSpace(p.Label) && IsSafeToken(p.ProductId) && IsSafeToken(p.Channel))
            .ToList();
        if (Office.Products.Count != before) problems.Add("Certains produits Office étaient incomplets : ils ont été ignorés.");
        if (Office.Architecture is not ("32" or "64")) { Office.Architecture = "64"; problems.Add("Architecture Office invalide : 64 bits utilisé."); }
        if (!IsSafeToken(Office.Language)) { Office.Language = "fr-fr"; problems.Add("Langue Office invalide : fr-fr utilisé."); }
        if (string.IsNullOrWhiteSpace(Office.SetupPath)) Office.SetupPath = @"OfficeODT\setup.exe";
        if (string.IsNullOrWhiteSpace(Brand.AppName)) Brand.AppName = "AtelierPC";
        Brand.Company ??= string.Empty;
        return problems;
    }

    /// <summary>Identifiant winget : lettres, chiffres, points, tirets, signes plus et soulignés.</summary>
    public static bool IsValidWingetId(string? id) =>
        !string.IsNullOrWhiteSpace(id) && id.Length <= 128 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or '+');

    /// <summary>Valeur insérée dans un fichier XML ODT : uniquement des caractères sûrs.</summary>
    public static bool IsSafeToken(string? s) =>
        !string.IsNullOrWhiteSpace(s) && s.Length <= 64 && s.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');
}

public enum ThemeChoice { Sombre, Clair }

/// <summary>Préférences de la clé (config/preferences.json).</summary>
public sealed class Preferences
{
    public ThemeChoice Theme { get; set; } = ThemeChoice.Sombre;
    public bool Simulation { get; set; }
    public List<string> Technicians { get; set; } = new();
    public string? LastTechnician { get; set; }

    public void Normalize()
    {
        Technicians ??= new List<string>();
        Technicians = Technicians
            .Select(CleanName).Where(n => n.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (LastTechnician is not null && !Technicians.Contains(LastTechnician, StringComparer.OrdinalIgnoreCase))
            LastTechnician = null;
    }

    public static string CleanName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var sb = new StringBuilder();
        foreach (var c in name.Trim())
            if (!char.IsControl(c) && c != '|') sb.Append(c);
        var s = sb.ToString().Trim();
        return s.Length > 40 ? s[..40] : s;
    }
}

/// <summary>Lecture / écriture JSON tolérante (fichier absent ou abîmé = valeurs par défaut).</summary>
public static class JsonStore
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    public sealed record LoadResult<T>(T Value, string? Error, bool Created);

    public static LoadResult<T> Load<T>(string path, Func<T> createDefault) where T : class
    {
        if (!File.Exists(path)) return new LoadResult<T>(createDefault(), null, true);
        try
        {
            var text = File.ReadAllText(path, Encoding.UTF8);
            var value = JsonSerializer.Deserialize<T>(text, Options);
            return value is null
                ? new LoadResult<T>(createDefault(), $"{Path.GetFileName(path)} est vide : valeurs par défaut utilisées.", false)
                : new LoadResult<T>(value, null, false);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new LoadResult<T>(createDefault(), $"{Path.GetFileName(path)} illisible ({ex.Message}) : valeurs par défaut utilisées.", false);
        }
    }

    /// <summary>Écriture atomique : fichier temporaire puis remplacement.</summary>
    public static void Save<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options), new UTF8Encoding(false));
        File.Move(tmp, path, overwrite: true);
    }
}
