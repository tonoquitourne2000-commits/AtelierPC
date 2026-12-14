using System.Text.Json;

namespace AtelierPC.Core.Config;

/// <summary>Logiciel du catalogue d'installation (façon Ninite), installé par WinGet depuis la source officielle « winget ».</summary>
public sealed record CatalogEntry
{
    public string Name { get; init; } = string.Empty;
    public string WingetId { get; init; } = string.Empty;
    public string Category { get; init; } = "Divers";
    public string Description { get; init; } = string.Empty;

    /// <summary>Deux lettres affichées dans la pastille (pas de logo de marque).</summary>
    public string Monogram
    {
        get
        {
            var words = Name.Split([' ', '-', '.', '(', ')'], StringSplitOptions.RemoveEmptyEntries)
                .Where(w => char.IsLetterOrDigit(w[0])).ToArray();
            if (words.Length == 0) return "?";
            if (words.Length == 1) return words[0].Length > 1 ? $"{char.ToUpperInvariant(words[0][0])}{char.ToLowerInvariant(words[0][1])}" : words[0].ToUpperInvariant();
            return $"{char.ToUpperInvariant(words[0][0])}{char.ToUpperInvariant(words[1][0])}";
        }
    }

    public SoftwareItem ToItem() => new() { Name = Name, WingetId = WingetId, Default = false };
}

/// <summary>
/// Catalogue de logiciels. La liste vient de config/catalogue.json (modifiable sans recompiler) ;
/// sans ce fichier, la liste intégrée ci-dessous est utilisée. Les logiciels ajoutés dans
/// Paramètres sont ajoutés dans la catégorie « Mes logiciels » s'ils n'y figurent pas déjà.
/// </summary>
public static class SoftwareCatalog
{
    public const string FileName = "catalogue.json";
    public const string CustomCategory = "Mes logiciels";

    /// <summary>Ordre d'affichage des catégories connues ; les autres suivent par ordre alphabétique.</summary>
    public static readonly string[] CategoryOrder =
    [
        CustomCategory, "Navigateurs", "Bureautique", "Multimédia", "Archives", "Communication",
        "Jeux", "Graphisme", "Diagnostic", "Assistance", "Développement",
    ];

    public static IReadOnlyList<CatalogEntry> Builtin { get; } =
    [
        new() { Category = "Navigateurs", Name = "Mozilla Firefox", WingetId = "Mozilla.Firefox.fr", Description = "Navigateur web libre, version française." },
        new() { Category = "Navigateurs", Name = "Google Chrome", WingetId = "Google.Chrome", Description = "Navigateur web de Google." },
        new() { Category = "Navigateurs", Name = "Brave", WingetId = "Brave.Brave", Description = "Navigateur avec blocage des publicités intégré." },
        new() { Category = "Navigateurs", Name = "Opera", WingetId = "Opera.Opera", Description = "Navigateur avec VPN de navigation intégré." },
        new() { Category = "Navigateurs", Name = "Vivaldi", WingetId = "Vivaldi.Vivaldi", Description = "Navigateur très personnalisable." },

        new() { Category = "Bureautique", Name = "LibreOffice", WingetId = "TheDocumentFoundation.LibreOffice", Description = "Suite bureautique libre : traitement de texte, tableur, présentations." },
        new() { Category = "Bureautique", Name = "ONLYOFFICE", WingetId = "ONLYOFFICE.DesktopEditors", Description = "Éditeurs de documents compatibles avec les formats Microsoft Office." },
        new() { Category = "Bureautique", Name = "Notepad++", WingetId = "Notepad++.Notepad++", Description = "Éditeur de texte et de code léger." },
        new() { Category = "Bureautique", Name = "Adobe Acrobat Reader", WingetId = "Adobe.Acrobat.Reader.64-bit", Description = "Lecteur de PDF d'Adobe (64 bits)." },
        new() { Category = "Bureautique", Name = "Foxit PDF Reader", WingetId = "Foxit.FoxitReader", Description = "Lecteur de PDF léger." },
        new() { Category = "Bureautique", Name = "PDF24 Creator", WingetId = "geeksoftwareGmbH.PDF24Creator", Description = "Création, fusion et compression de PDF, hors ligne." },

        new() { Category = "Multimédia", Name = "VLC media player", WingetId = "VideoLAN.VLC", Description = "Lit presque tous les formats audio et vidéo." },
        new() { Category = "Multimédia", Name = "Audacity", WingetId = "Audacity.Audacity", Description = "Enregistrement et montage audio." },
        new() { Category = "Multimédia", Name = "Spotify", WingetId = "Spotify.Spotify", Description = "Écoute de musique en ligne." },
        new() { Category = "Multimédia", Name = "HandBrake", WingetId = "HandBrake.HandBrake", Description = "Conversion et compression de vidéos." },
        new() { Category = "Multimédia", Name = "OBS Studio", WingetId = "OBSProject.OBSStudio", Description = "Enregistrement d'écran et diffusion en direct." },
        new() { Category = "Multimédia", Name = "K-Lite Codec Pack", WingetId = "CodecGuide.K-LiteCodecPack.Standard", Description = "Codecs audio et vidéo pour le lecteur Windows." },

        new() { Category = "Archives", Name = "7-Zip", WingetId = "7zip.7zip", Description = "Compression et extraction d'archives (zip, 7z, rar…)." },
        new() { Category = "Archives", Name = "WinRAR", WingetId = "RARLab.WinRAR", Description = "Archiveur RAR et ZIP (licence payante après essai)." },
        new() { Category = "Archives", Name = "PeaZip", WingetId = "Giorgiotani.Peazip", Description = "Archiveur libre, alternative à 7-Zip." },

        new() { Category = "Communication", Name = "Mozilla Thunderbird", WingetId = "Mozilla.Thunderbird.fr", Description = "Messagerie électronique libre, version française." },
        new() { Category = "Communication", Name = "Microsoft Teams", WingetId = "Microsoft.Teams", Description = "Réunions et discussions d'équipe." },
        new() { Category = "Communication", Name = "Zoom Workplace", WingetId = "Zoom.Zoom", Description = "Visioconférence." },
        new() { Category = "Communication", Name = "Signal", WingetId = "OpenWhisperSystems.Signal", Description = "Messagerie chiffrée (avec le téléphone associé)." },
        new() { Category = "Communication", Name = "Telegram Desktop", WingetId = "Telegram.TelegramDesktop", Description = "Messagerie instantanée." },

        new() { Category = "Jeux", Name = "Steam", WingetId = "Valve.Steam", Description = "Boutique et bibliothèque de jeux PC." },
        new() { Category = "Jeux", Name = "Epic Games Launcher", WingetId = "EpicGames.EpicGamesLauncher", Description = "Boutique et lanceur de jeux Epic." },
        new() { Category = "Jeux", Name = "GOG GALAXY", WingetId = "GOG.Galaxy", Description = "Lanceur de jeux GOG sans DRM." },
        new() { Category = "Jeux", Name = "Ubisoft Connect", WingetId = "Ubisoft.Connect", Description = "Lanceur des jeux Ubisoft." },
        new() { Category = "Jeux", Name = "EA app", WingetId = "ElectronicArts.EADesktop", Description = "Lanceur des jeux Electronic Arts." },
        new() { Category = "Jeux", Name = "Battle.net", WingetId = "Blizzard.BattleNet", Description = "Lanceur des jeux Blizzard." },
        new() { Category = "Jeux", Name = "Discord", WingetId = "Discord.Discord", Description = "Discussions vocales et textuelles entre joueurs." },
        new() { Category = "Jeux", Name = "itch", WingetId = "ItchIo.Itch", Description = "Lanceur de jeux indépendants itch.io." },

        new() { Category = "Graphisme", Name = "GIMP", WingetId = "GIMP.GIMP", Description = "Retouche photo libre." },
        new() { Category = "Graphisme", Name = "Paint.NET", WingetId = "dotPDN.PaintDotNet", Description = "Retouche d'images simple et rapide." },
        new() { Category = "Graphisme", Name = "IrfanView", WingetId = "IrfanSkiljan.IrfanView", Description = "Visionneuse d'images très légère." },
        new() { Category = "Graphisme", Name = "XnView MP", WingetId = "XnSoft.XnViewMP", Description = "Visionneuse et convertisseur d'images." },
        new() { Category = "Graphisme", Name = "Inkscape", WingetId = "Inkscape.Inkscape", Description = "Dessin vectoriel libre." },
        new() { Category = "Graphisme", Name = "Krita", WingetId = "KDE.Krita", Description = "Peinture numérique libre." },
        new() { Category = "Graphisme", Name = "Blender", WingetId = "BlenderFoundation.Blender", Description = "Modélisation et animation 3D." },

        new() { Category = "Diagnostic", Name = "CrystalDiskInfo", WingetId = "CrystalDewWorld.CrystalDiskInfo", Description = "Santé SMART des disques." },
        new() { Category = "Diagnostic", Name = "CrystalDiskMark", WingetId = "CrystalDewWorld.CrystalDiskMark", Description = "Mesure des débits des disques." },
        new() { Category = "Diagnostic", Name = "CPU-Z", WingetId = "CPUID.CPU-Z", Description = "Détails du processeur, de la carte mère et de la mémoire." },
        new() { Category = "Diagnostic", Name = "GPU-Z", WingetId = "TechPowerUp.GPU-Z", Description = "Détails et capteurs de la carte graphique." },
        new() { Category = "Diagnostic", Name = "HWiNFO", WingetId = "REALiX.HWiNFO", Description = "Inventaire matériel et capteurs détaillés." },
        new() { Category = "Diagnostic", Name = "HWMonitor", WingetId = "CPUID.HWMonitor", Description = "Températures, tensions et ventilateurs." },
        new() { Category = "Diagnostic", Name = "Everything", WingetId = "voidtools.Everything", Description = "Recherche instantanée de fichiers." },
        new() { Category = "Diagnostic", Name = "TreeSize Free", WingetId = "JAMSoftware.TreeSize.Free", Description = "Repère ce qui occupe l'espace disque." },
        new() { Category = "Diagnostic", Name = "Rufus", WingetId = "Rufus.Rufus", Description = "Création de clés USB d'installation." },
        new() { Category = "Diagnostic", Name = "Ventoy", WingetId = "Ventoy.Ventoy", Description = "Clé USB multi-systèmes à partir de fichiers ISO." },

        new() { Category = "Assistance", Name = "AnyDesk", WingetId = "AnyDesk.AnyDesk", Description = "Prise en main à distance." },
        new() { Category = "Assistance", Name = "TeamViewer", WingetId = "TeamViewer.TeamViewer", Description = "Prise en main à distance (licence pro pour un usage commercial)." },

        new() { Category = "Développement", Name = "Visual Studio Code", WingetId = "Microsoft.VisualStudioCode", Description = "Éditeur de code de Microsoft." },
        new() { Category = "Développement", Name = "Python 3.13", WingetId = "Python.Python.3.13", Description = "Langage de programmation Python." },
        new() { Category = "Développement", Name = "Git", WingetId = "Git.Git", Description = "Gestion de versions." },
        new() { Category = "Développement", Name = "Node.js LTS", WingetId = "OpenJS.NodeJS.LTS", Description = "Environnement JavaScript (version à support long)." },
        new() { Category = "Développement", Name = "PowerShell 7", WingetId = "Microsoft.PowerShell", Description = "Interpréteur de commandes moderne." },
        new() { Category = "Développement", Name = "Windows Terminal", WingetId = "Microsoft.WindowsTerminal", Description = "Terminal à onglets de Microsoft." },
    ];

    /// <summary>
    /// Charge le catalogue : fichier de configuration s'il existe et se lit, sinon liste intégrée.
    /// <paramref name="warning"/> reçoit la raison d'un retour à la liste intégrée.
    /// </summary>
    public static IReadOnlyList<CatalogEntry> Load(string configDir, IEnumerable<SoftwareItem> custom, out string? warning)
    {
        warning = null;
        IReadOnlyList<CatalogEntry> list = Builtin;
        var file = Path.Combine(configDir, FileName);
        if (File.Exists(file))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<CatalogEntry[]>(File.ReadAllText(file), new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                if (parsed is { Length: > 0 }) list = parsed;
                else warning = $"{FileName} est vide : catalogue intégré utilisé.";
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                warning = $"{FileName} illisible ({ex.Message}) : catalogue intégré utilisé.";
            }
        }
        return Merge(list, custom);
    }

    /// <summary>Fusionne, valide (identifiants WinGet) et ordonne les entrées ; les doublons d'identifiant sont ignorés.</summary>
    public static IReadOnlyList<CatalogEntry> Merge(IEnumerable<CatalogEntry> entries, IEnumerable<SoftwareItem> custom)
    {
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<CatalogEntry>();
        foreach (var e in entries)
        {
            if (!IsUsable(e.WingetId) || string.IsNullOrWhiteSpace(e.Name) || !known.Add(e.WingetId)) continue;
            result.Add(e with { Category = string.IsNullOrWhiteSpace(e.Category) ? "Divers" : e.Category.Trim(), Name = e.Name.Trim() });
        }
        foreach (var s in custom)
        {
            if (!IsUsable(s.WingetId) || string.IsNullOrWhiteSpace(s.Name) || !known.Add(s.WingetId)) continue;
            result.Add(new CatalogEntry { Name = s.Name.Trim(), WingetId = s.WingetId, Category = CustomCategory, Description = "Ajouté dans Paramètres." });
        }
        return result
            .OrderBy(e => CategoryRank(e.Category)).ThenBy(e => e.Category, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public static int CategoryRank(string category)
    {
        var i = Array.FindIndex(CategoryOrder, c => c.Equals(category, StringComparison.OrdinalIgnoreCase));
        return i < 0 ? CategoryOrder.Length : i;
    }

    /// <summary>Identifiant WinGet utilisable : format valide et premier caractère alphanumérique (pas d'option déguisée).</summary>
    public static bool IsUsable(string? id) =>
        !string.IsNullOrWhiteSpace(id) && char.IsAsciiLetterOrDigit(id[0]) && AppSettings.IsValidWingetId(id);
}
