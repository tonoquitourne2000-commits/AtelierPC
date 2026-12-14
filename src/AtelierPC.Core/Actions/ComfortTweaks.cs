using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;

namespace AtelierPC.Core.Actions;

/// <summary>Valeur de Registre modifiée par un réglage de confort. <c>null</c> = valeur supprimée.</summary>
public sealed record TweakValue(string Key, string Name, object? Applied, object? WindowsDefault, bool IsString = false);

/// <summary>Réglage de confort réversible, décrit par les valeurs de Registre qu'il pose.</summary>
public sealed record ComfortTweak(
    string Id, string Title, string Description, string RunLabel, string UndoLabel,
    string AppliedState, string DefaultState, IReadOnlyList<TweakValue> Values,
    bool Windows11Only = false, bool RefreshExplorer = false, bool Machine = false);

/// <summary>Valeur d'origine sauvegardée avant la première modification (absente = null).</summary>
public sealed class SavedValue
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Existed { get; set; }
    public uint? Dword { get; set; }
    public string? Text { get; set; }
}

/// <summary>Valeurs d'origine des réglages de confort, par PC (Etat\&lt;PC&gt;_personnalisation.json).</summary>
public sealed class TweakSnapshot
{
    public string MachineName { get; set; } = "";
    public Dictionary<string, List<SavedValue>> Tweaks { get; set; } = new();
}

/// <summary>
/// Réglages de confort de Windows 10 et 11 (icônes du bureau, Explorateur, barre des tâches, menu Démarrer…).
/// Avant la première modification d'un réglage, ses valeurs actuelles sont sauvegardées :
/// « Revenir à l'origine » remet exactement l'état trouvé sur le PC, et non l'état par défaut de Windows.
/// </summary>
public static class ComfortTweaks
{
    public const string HideIconsKey = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel";
    public const string AdvancedKey = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    public const string ThemeKey = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    public const string SearchKey = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Search";
    public const string ContentKey = @"HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    public const string ExplorerPolicyKey = @"HKCU\Software\Policies\Microsoft\Windows\Explorer";
    public const string WidgetsPolicyKey = @"HKLM\SOFTWARE\Policies\Microsoft\Dsh";
    public const string KeyboardDefaultKey = @"HKU\.DEFAULT\Control Panel\Keyboard";
    public const string RestoreAllId = "personnalisation-restaurer";

    public const string ThisPcId = "bureau-ce-pc";

    public static readonly IReadOnlyList<ComfortTweak> All = new ComfortTweak[]
    {
        // --- Bureau -------------------------------------------------------------------------------
        Icon(ThisPcId, "Ce PC", "{20D04FE0-3AEA-1069-A2D8-08002B30309D}",
            "Ajoute l'icône « Ce PC » sur le bureau, en un clic : accès direct aux disques et à la clé USB."),
        Icon("bureau-utilisateur", "Dossier de l'utilisateur", "{59031A47-3F72-44A7-89C5-5595FE6B30EE}",
            "Ajoute le dossier personnel (Documents, Images, Téléchargements…) sur le bureau."),
        Icon("bureau-reseau", "Réseau", "{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}",
            "Ajoute l'icône « Réseau » sur le bureau (partages et appareils du réseau local)."),
        Icon("bureau-panneau", "Panneau de configuration", "{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}",
            "Ajoute le Panneau de configuration sur le bureau."),

        // --- Explorateur --------------------------------------------------------------------------
        new("explorateur-extensions", "Extensions des fichiers",
            "Affiche l'extension des fichiers (.pdf, .docx, .exe…) : utile pour repérer une pièce jointe dangereuse.",
            "Afficher", "Revenir à l'origine", "Affichées", "Masquées",
            new[] { new TweakValue(AdvancedKey, "HideFileExt", 0u, 1u) }, RefreshExplorer: true),
        new("explorateur-caches", "Fichiers cachés",
            "Affiche les fichiers et dossiers cachés dans l'Explorateur (dossier AppData, fichiers de configuration…).",
            "Afficher", "Revenir à l'origine", "Affichés", "Masqués",
            new[] { new TweakValue(AdvancedKey, "Hidden", 1u, 2u) }, RefreshExplorer: true),
        new("explorateur-ce-pc", "Explorateur ouvert sur « Ce PC »",
            "L'Explorateur s'ouvre sur « Ce PC » (disques et clés USB) au lieu de « Accueil / Accès rapide ».",
            "Ouvrir sur Ce PC", "Revenir à l'origine", "Ce PC", "Accueil",
            new[] { new TweakValue(AdvancedKey, "LaunchTo", 1u, null) }),

        // --- Barre des tâches et menu Démarrer ----------------------------------------------------------
        new("barre-recherche-icone", "Recherche : icône seule",
            "Remplace la grande zone de recherche de la barre des tâches par une simple loupe.",
            "Icône seule", "Revenir à l'origine", "Icône", "Zone de recherche",
            new[] { new TweakValue(SearchKey, "SearchboxTaskbarMode", 1u, null) }, RefreshExplorer: true),
        new("barre-vue-taches", "Bouton Vue des tâches",
            "Masque le bouton « Vue des tâches » de la barre des tâches.",
            "Masquer", "Revenir à l'origine", "Masqué", "Affiché",
            new[] { new TweakValue(AdvancedKey, "ShowTaskViewButton", 0u, null) }, RefreshExplorer: true),
        new("barre-widgets", "Widgets (actualités et météo)",
            "Désactive les Widgets de Windows 11 et le flux d'actualités de Windows 10 (stratégie pour tous les comptes).",
            "Désactiver", "Revenir à l'origine", "Désactivés", "Actifs",
            new[]
            {
                new TweakValue(WidgetsPolicyKey, "AllowNewsAndInterests", 0u, null),
                new TweakValue(@"HKLM\SOFTWARE\Policies\Microsoft\Windows\Windows Feeds", "EnableFeeds", 0u, null),
            }, Machine: true),
        new("demarrer-suggestions", "Suggestions et publicités",
            "Coupe les applications suggérées, astuces et publicités du menu Démarrer et de l'écran de verrouillage.",
            "Désactiver", "Revenir à l'origine", "Désactivées", "Actives",
            new[]
            {
                new TweakValue(ContentKey, "SystemPaneSuggestionsEnabled", 0u, null),
                new TweakValue(ContentKey, "SubscribedContent-338388Enabled", 0u, null),
                new TweakValue(ContentKey, "SubscribedContent-338389Enabled", 0u, null),
                new TweakValue(ContentKey, "SubscribedContent-353694Enabled", 0u, null),
                new TweakValue(ContentKey, "SoftLandingEnabled", 0u, null),
                new TweakValue(ContentKey, "SilentInstalledAppsEnabled", 0u, null),
            }),
        new("demarrer-bing", "Recherche Web dans le menu Démarrer",
            "Le menu Démarrer ne cherche plus sur Internet (Bing) : seulement dans les applications et fichiers du PC.",
            "Désactiver", "Revenir à l'origine", "Locale uniquement", "Avec le Web",
            new[] { new TweakValue(ExplorerPolicyKey, "DisableSearchBoxSuggestions", 1u, null) }, RefreshExplorer: true),

        // --- Apparence et clavier --------------------------------------------------------------------------
        new("apparence-sombre", "Mode sombre",
            "Passe Windows et les applications en thème sombre.",
            "Activer", "Revenir à l'origine", "Sombre", "Clair",
            new[]
            {
                new TweakValue(ThemeKey, "AppsUseLightTheme", 0u, 1u),
                new TweakValue(ThemeKey, "SystemUsesLightTheme", 0u, 1u),
            }),
        new("clavier-verr-num", "Verr. num. au démarrage",
            "Active le pavé numérique dès l'écran de connexion (saisie du code PIN ou du mot de passe).",
            "Activer", "Revenir à l'origine", "Activé", "Désactivé",
            new[] { new TweakValue(KeyboardDefaultKey, "InitialKeyboardIndicators", "2", "0", IsString: true) }, Machine: true),
    };

    private static ComfortTweak Icon(string id, string name, string clsid, string description) =>
        new(id, $"Icône « {name} » sur le bureau", description, "Afficher", "Revenir à l'origine", "Affichée", "Masquée",
            new[] { new TweakValue(HideIconsKey, clsid, 0u, 1u) }, RefreshExplorer: true);

    public static string SnapshotFile(KitPaths paths, string machine) =>
        Path.Combine(paths.StateDir, $"{FileLogSink.SafeName(machine)}_personnalisation.json");

    public static TweakSnapshot LoadSnapshot(KitPaths paths, string machine)
    {
        var f = SnapshotFile(paths, machine);
        if (!File.Exists(f)) return new TweakSnapshot { MachineName = machine };
        var r = JsonStore.Load(f, () => new TweakSnapshot { MachineName = machine });
        return r.Value;
    }

    public static IEnumerable<ActionDefinition> Create()
    {
        foreach (var t in All)
        {
            var tweak = t;
            yield return new ActionDefinition
            {
                Id = tweak.Id,
                Title = tweak.Title,
                Description = tweak.Description,
                Page = AppPage.Personnalisation,
                Risk = RiskLevel.ModifieLeSysteme,
                RunLabel = tweak.RunLabel,
                UndoLabel = tweak.UndoLabel,
                Note = tweak.Machine ? "S'applique à tous les comptes du PC" : PersonalizationActions.UserScopeNote,
                Run = ctx => Apply(ctx, tweak),
                Undo = ctx => Restore(ctx, tweak),
                ReadState = ctx => ReadState(ctx, tweak),
            };
        }
        yield return new ActionDefinition
        {
            Id = RestoreAllId,
            Title = "Revenir aux réglages d'origine",
            Description = "Remet tous les réglages de confort modifiés par AtelierPC sur ce PC exactement comme ils étaient avant la première modification.",
            Page = AppPage.Personnalisation,
            Risk = RiskLevel.ModifieLeSysteme,
            RunLabel = "Tout restaurer",
            Confirmation = "Remettre tous les réglages de confort modifiés par AtelierPC dans leur état d'origine ?",
            Run = RestoreAll,
            ReadState = ctx =>
            {
                var n = LoadSnapshot(ctx.Paths, ctx.MachineName).Tweaks.Count;
                return Task.FromResult<string?>(n == 0 ? "Aucun réglage modifié" : $"{n} réglage(s) modifié(s)");
            },
        };
    }

    private static async Task<object?> ReadValue(ActionContext ctx, TweakValue v) =>
        v.IsString ? await WindowsOps.RegQueryString(ctx, v.Key, v.Name).ConfigureAwait(false)
                   : await WindowsOps.RegQueryDword(ctx, v.Key, v.Name).ConfigureAwait(false);

    private static bool SameValue(object? a, object? b) => a switch
    {
        null => b is null,
        uint x => b is uint y && x == y,
        string s => b is string t && string.Equals(s.Trim(), t.Trim(), StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    public static async Task<string?> ReadState(ActionContext ctx, ComfortTweak t)
    {
        bool applied = true;
        foreach (var v in t.Values)
            if (!SameValue(v.Applied, await ReadValue(ctx, v).ConfigureAwait(false))) applied = false;
        return applied ? t.AppliedState : t.DefaultState;
    }

    private static async Task<bool> Write(ActionContext ctx, string key, string name, object? value, bool isString) => value switch
    {
        null => await WindowsOps.RegDeleteValue(ctx, key, name).ConfigureAwait(false),
        uint d => await WindowsOps.RegAddDword(ctx, key, name, d).ConfigureAwait(false),
        string s when isString => await WindowsOps.RegAddString(ctx, key, name, s).ConfigureAwait(false),
        _ => false,
    };

    public static async Task<ActionResult> Apply(ActionContext ctx, ComfortTweak t)
    {
        // Sauvegarde des valeurs actuelles, une seule fois (la première sauvegarde est l'état d'origine).
        var snap = LoadSnapshot(ctx.Paths, ctx.MachineName);
        if (!snap.Tweaks.ContainsKey(t.Id))
        {
            var saved = new List<SavedValue>();
            foreach (var v in t.Values)
            {
                var current = await ReadValue(ctx, v).ConfigureAwait(false);
                saved.Add(new SavedValue { Key = v.Key, Name = v.Name, Existed = current is not null, Dword = current as uint?, Text = current as string });
            }
            snap.Tweaks[t.Id] = saved;
            if (!ctx.Simulation) JsonStore.Save(SnapshotFile(ctx.Paths, ctx.MachineName), snap);
        }

        var checks = new List<(bool, string)>();
        foreach (var v in t.Values)
            checks.Add((await Write(ctx, v.Key, v.Name, v.Applied, v.IsString).ConfigureAwait(false), v.Name));
        if (t.RefreshExplorer) await RefreshShell(ctx).ConfigureAwait(false);
        return WindowsOps.Summarize(checks, $"{t.Title} : {t.AppliedState.ToLowerInvariant()}." + (t.RefreshExplorer ? "" : " Visible à la prochaine ouverture de session si besoin."));
    }

    public static async Task<ActionResult> Restore(ActionContext ctx, ComfortTweak t)
    {
        var snap = LoadSnapshot(ctx.Paths, ctx.MachineName);
        var checks = new List<(bool, string)>();
        string message;
        if (snap.Tweaks.TryGetValue(t.Id, out var saved))
        {
            foreach (var s in saved)
            {
                var def = t.Values.FirstOrDefault(v => v.Key == s.Key && v.Name == s.Name);
                object? original = !s.Existed ? null : (object?)s.Dword ?? s.Text;
                checks.Add((await Write(ctx, s.Key, s.Name, original, def?.IsString ?? s.Text is not null).ConfigureAwait(false), s.Name));
            }
            message = $"{t.Title} : réglage d'origine restauré.";
        }
        else
        {
            // Jamais modifié par AtelierPC sur ce PC : retour au comportement par défaut de Windows.
            foreach (var v in t.Values)
                checks.Add((await Write(ctx, v.Key, v.Name, v.WindowsDefault, v.IsString).ConfigureAwait(false), v.Name));
            message = $"{t.Title} : réglage par défaut de Windows rétabli (aucun état d'origine sauvegardé sur ce PC).";
        }
        if (t.RefreshExplorer) await RefreshShell(ctx).ConfigureAwait(false);
        var result = WindowsOps.Summarize(checks, message);
        if (result.Status == ActionStatus.Reussi && snap.Tweaks.Remove(t.Id) && !ctx.Simulation)
            JsonStore.Save(SnapshotFile(ctx.Paths, ctx.MachineName), snap);
        return result;
    }

    public static async Task<ActionResult> RestoreAll(ActionContext ctx)
    {
        var snap = LoadSnapshot(ctx.Paths, ctx.MachineName);
        if (snap.Tweaks.Count == 0) return ActionResult.Ok("Aucun réglage de confort n'a été modifié par AtelierPC sur ce PC.");
        var results = new List<ActionResult>();
        foreach (var id in snap.Tweaks.Keys.ToList())
        {
            var t = All.FirstOrDefault(x => x.Id == id);
            if (t is null) continue;
            ctx.Step($"Restauration : {t.Title}");
            results.Add(await Restore(ctx, t).ConfigureAwait(false));
        }
        return ActionResult.Combine(results, $"{results.Count} réglage(s) remis dans leur état d'origine.");
    }

    /// <summary>Demande à l'Explorateur de relire les réglages (icônes du bureau, options d'affichage).</summary>
    private static async Task RefreshShell(ActionContext ctx)
    {
        await ctx.RunScript("RefreshShell.ps1").ConfigureAwait(false);
    }
}
