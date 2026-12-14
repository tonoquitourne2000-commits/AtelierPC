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

    /// <summary>
    /// Clé de licence obligatoire. Non renseigné : déduit de l'identifiant
    /// (les éditions « …Volume » demandent une clé ; Microsoft 365 et les éditions
    /// « …Retail » s'activent avec le compte Microsoft du client).
    /// </summary>
    public bool? RequiresKey { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool KeyNeeded => RequiresKey ?? ProductId.EndsWith("Volume", StringComparison.OrdinalIgnoreCase);

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsSubscription => ProductId.StartsWith("O365", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Réglages de la mise à niveau de Windows.</summary>
public sealed class WindowsSettings
{
    /// <summary>Version de Windows 11 visée par « Mettre à niveau » (ex. « 26H2 »).</summary>
    public string TargetVersion { get; set; } = "26H2";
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
    /// <summary>Activité, affichée sous le nom dans les rapports.</summary>
    public string Tagline { get; set; } = "Récupération de données – Diagnostic informatique";
    /// <summary>Coordonnées affichées dans les rapports (plusieurs lignes possibles).</summary>
    public string Contact { get; set; } = "Sur rendez-vous : 8h00 – 22h30 · Contact de préférence par SMS : 06 17 28 33 76";
}

/// <summary>Contenu de config/settings.json, commun à tous les techniciens.</summary>
public sealed class AppSettings
{
    /// <summary>Version du format du fichier (2 = AtelierPC 2.0).</summary>
    public int Version { get; set; }
    public BrandSettings Brand { get; set; } = new();
    public List<SoftwareItem> Software { get; set; } = new();
    public OfficeSettings Office { get; set; } = new();
    public WindowsSettings Windows { get; set; } = new();

    public const int CurrentVersion = 3;

    /// <summary>Éditions Office proposées par défaut (Microsoft 365 Personnel en premier).</summary>
    public static List<OfficeProduct> DefaultOfficeProducts() => new()
    {
        new OfficeProduct { Label = "Microsoft 365 Personnel / Famille (abonnement, activation par compte Microsoft)", ProductId = "O365HomePremRetail", Channel = "Current", RequiresKey = false },
        new OfficeProduct { Label = "Microsoft 365 Business Standard / Apps for business (abonnement professionnel)", ProductId = "O365BusinessRetail", Channel = "Current", RequiresKey = false },
        new OfficeProduct { Label = "Office Famille 2024 (achat unique, activation par compte Microsoft)", ProductId = "Home2024Retail", Channel = "Current", RequiresKey = false },
        new OfficeProduct { Label = "Office Famille et Petite Entreprise 2024 (achat unique, activation par compte Microsoft)", ProductId = "HomeBusiness2024Retail", Channel = "Current", RequiresKey = false },
        new OfficeProduct { Label = "Office LTSC Professionnel Plus 2024 (licence en volume, clé requise)", ProductId = "ProPlus2024Volume", Channel = "PerpetualVL2024", RequiresKey = true },
        new OfficeProduct { Label = "Office LTSC Standard 2024 (licence en volume, clé requise)", ProductId = "Standard2024Volume", Channel = "PerpetualVL2024", RequiresKey = true },
    };

    /// <summary>
    /// Met à jour un fichier d'une version précédente d'AtelierPC.
    /// Renvoie vrai si le contenu a changé (le fichier doit alors être réenregistré).
    /// </summary>
    public bool Migrate()
    {
        if (Version >= CurrentVersion) return false;
        Office ??= new OfficeSettings();
        Office.Products ??= new List<OfficeProduct>();
        if (Version < 2)
        {
            // V1 → V2 : ajout de Microsoft 365 et d'Office 2024 en tête de liste.
            var missing = DefaultOfficeProducts()
                .Where(d => d.KeyNeeded == false && !Office.Products.Any(p => string.Equals(p?.ProductId, d.ProductId, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            Office.Products.InsertRange(0, missing);
        }
        if (Version < 3)
        {
            // V2 → V3 : versions françaises des logiciels Mozilla (le paquet « Mozilla.Firefox » s'installe en anglais).
            Software ??= new List<SoftwareItem>();
            foreach (var item in Software.Where(i => i is not null))
            {
                if (FrenchPackages.TryGetValue(item.WingetId ?? string.Empty, out var fr))
                {
                    item.WingetId = fr.Id;
                    if (string.Equals(item.Name, fr.OldName, StringComparison.OrdinalIgnoreCase)) item.Name = fr.NewName;
                }
            }
        }
        Windows ??= new WindowsSettings();
        Version = CurrentVersion;
        return true;
    }

    /// <summary>Paquets winget qui existent en version française distincte (l'original s'installe en anglais).</summary>
    public static readonly IReadOnlyDictionary<string, (string Id, string OldName, string NewName)> FrenchPackages =
        new Dictionary<string, (string, string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Mozilla.Firefox"] = ("Mozilla.Firefox.fr", "Mozilla Firefox", "Mozilla Firefox (français)"),
            ["Mozilla.Firefox.ESR"] = ("Mozilla.Firefox.ESR.fr", "Mozilla Firefox ESR", "Mozilla Firefox ESR (français)"),
            ["Mozilla.Thunderbird"] = ("Mozilla.Thunderbird.fr", "Mozilla Thunderbird", "Mozilla Thunderbird (français)"),
        };

    public static AppSettings CreateDefault() => new()
    {
        Version = CurrentVersion,
        Software =
        {
            new SoftwareItem { Name = "Mozilla Firefox (français)", WingetId = "Mozilla.Firefox.fr" },
            new SoftwareItem { Name = "VLC media player", WingetId = "VideoLAN.VLC" },
            new SoftwareItem { Name = "7-Zip", WingetId = "7zip.7zip" },
        },
        Office = new OfficeSettings { Products = DefaultOfficeProducts() },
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
        Windows ??= new WindowsSettings();
        if (!IsWindowsVersion(Windows.TargetVersion)) { Windows.TargetVersion = "26H2"; problems.Add("Version de Windows visée invalide : 26H2 utilisée."); }
        if (string.IsNullOrWhiteSpace(Brand.AppName)) Brand.AppName = "AtelierPC";
        Brand.Company ??= string.Empty;
        Brand.Tagline ??= string.Empty;
        Brand.Contact ??= string.Empty;
        return problems;
    }

    /// <summary>Identifiant winget : lettres, chiffres, points, tirets, signes plus et soulignés.</summary>
    public static bool IsValidWingetId(string? id) =>
        !string.IsNullOrWhiteSpace(id) && id.Length <= 128 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or '+');

    /// <summary>Version de Windows au format « 26H2 ».</summary>
    public static bool IsWindowsVersion(string? v) =>
        v is { Length: 4 } && char.IsAsciiDigit(v[0]) && char.IsAsciiDigit(v[1]) && (v[2] is 'H' or 'h') && v[3] is '1' or '2';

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
