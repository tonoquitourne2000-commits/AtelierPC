using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;
using AtelierPC.Core.Parsing;

namespace AtelierPC.Core.Actions;

/// <summary>Personnalisation : chaque réglage est réversible et affiche son état actuel.</summary>
public static class PersonalizationActions
{
    public const string ClassicMenuClsidKey = @"HKCU\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
    public const string ClassicMenuKey = ClassicMenuClsidKey + @"\InprocServer32";
    public const string ExplorerAdvancedKey = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    public const string PhotoViewerAssocKey = @"HKLM\SOFTWARE\Microsoft\Windows Photo Viewer\Capabilities\FileAssociations";
    public const string EdgePolicyKey = @"HKLM\SOFTWARE\Policies\Microsoft\Edge";
    public const string EdgeUpdatePolicyKey = @"HKLM\SOFTWARE\Policies\Microsoft\EdgeUpdate";

    /// <summary>Extensions associées à la visionneuse. .tif/.tiff le sont déjà par Windows et ne sont jamais retirées.</summary>
    public static readonly string[] PhotoExtensions = { ".jpg", ".jpeg", ".jpe", ".jfif", ".png", ".bmp", ".dib", ".gif" };

    public const string UserScopeNote = "S'applique au compte Windows en cours";

    public static IEnumerable<ActionDefinition> Create()
    {
        yield return new ActionDefinition
        {
            Id = ActionIds.ClassicContextMenu,
            Title = "Clic droit classique",
            Description = "Windows 11 : affiche directement le menu du clic droit complet, comme sous Windows 10, sans passer par « Afficher plus d'options ».",
            Page = AppPage.Personnalisation,
            Risk = RiskLevel.ModifieLeSysteme,
            RunLabel = "Activer",
            Note = UserScopeNote + " · visible après redémarrage de l'Explorateur",
            Run = async ctx => await WindowsOps.RegAddEmptyDefault(ctx, ClassicMenuKey).ConfigureAwait(false)
                ? ActionResult.Ok("Clic droit classique activé. Redémarrez l'Explorateur pour le voir.")
                : ActionResult.Failed("Le Registre a refusé la modification."),
            Undo = RemoveClassicMenu,
            UndoLabel = "Menu Windows 11",
            ReadState = async ctx => await WindowsOps.RegKeyExists(ctx, ClassicMenuKey).ConfigureAwait(false) ? "Classique" : "Windows 11",
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.TaskbarLeft,
            Title = "Barre des tâches à gauche",
            Description = "Windows 11 : aligne le bouton Démarrer et les icônes à gauche, comme sous Windows 10.",
            Page = AppPage.Personnalisation,
            Risk = RiskLevel.ModifieLeSysteme,
            RunLabel = "Aligner à gauche",
            Note = UserScopeNote,
            Run = async ctx => await WindowsOps.RegAddDword(ctx, ExplorerAdvancedKey, "TaskbarAl", 0).ConfigureAwait(false)
                ? ActionResult.Ok("Barre des tâches alignée à gauche.")
                : ActionResult.Failed("Le Registre a refusé la modification."),
            Undo = async ctx => await WindowsOps.RegAddDword(ctx, ExplorerAdvancedKey, "TaskbarAl", 1).ConfigureAwait(false)
                ? ActionResult.Ok("Barre des tâches recentrée.")
                : ActionResult.Failed("Le Registre a refusé la modification."),
            UndoLabel = "Centrer",
            ReadState = async ctx => await WindowsOps.RegQueryDword(ctx, ExplorerAdvancedKey, "TaskbarAl").ConfigureAwait(false) == 0 ? "À gauche" : "Centrée",
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.PhotoViewer,
            Title = "Ancienne visionneuse de photos",
            Description = "Réactive la Visionneuse de photos Windows pour JPG, PNG, GIF et BMP, puis ouvre les applications par défaut pour la choisir. L'appli Photos reste installée.",
            Page = AppPage.Personnalisation,
            Risk = RiskLevel.ModifieLeSysteme,
            RunLabel = "Réactiver",
            Run = EnablePhotoViewer,
            Undo = DisablePhotoViewer,
            UndoLabel = "Retirer",
            ReadState = async ctx => await WindowsOps.RegQueryString(ctx, PhotoViewerAssocKey, ".jpg").ConfigureAwait(false) is not null ? "Disponible" : "Non disponible",
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.F8BootMenu,
            Title = "Touche F8 au démarrage",
            Description = "Réactive le menu de démarrage avancé accessible par F8 (mode sans échec). Le démarrage peut être un peu plus lent.",
            Page = AppPage.Personnalisation,
            Risk = RiskLevel.ModifieLeSysteme,
            RunLabel = "Activer F8",
            Run = ctx => SetBootMenuPolicy(ctx, "Legacy"),
            Undo = ctx => SetBootMenuPolicy(ctx, "Standard"),
            UndoLabel = "Démarrage standard",
            ReadState = async ctx =>
            {
                var o = await ctx.Read(ctx.Tools.Sys32("bcdedit.exe"), "/enum", "{current}").ConfigureAwait(false);
                if (o.ExitCode != 0) return null;
                return WindowsOutputParsers.ParseBootMenuPolicy(o.Text).Equals("Legacy", StringComparison.OrdinalIgnoreCase) ? "F8 actif" : "Standard";
            },
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.EdgeQuiet,
            Title = "Microsoft Edge discret",
            Description = "Empêche Edge de se précharger au démarrage, de tourner en arrière-plan, d'afficher son assistant de premier lancement et de recréer son raccourci. Edge n'est pas désinstallé.",
            Page = AppPage.Personnalisation,
            Risk = RiskLevel.ModifieLeSysteme,
            RunLabel = "Appliquer",
            Run = EnableEdgeQuiet,
            Undo = DisableEdgeQuiet,
            UndoLabel = "Rétablir",
            ReadState = async ctx => await WindowsOps.RegQueryDword(ctx, EdgePolicyKey, "StartupBoostEnabled").ConfigureAwait(false) == 0 ? "Appliqué" : "Par défaut",
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.RestartExplorer,
            Title = "Redémarrer l'Explorateur",
            Description = "Applique les changements de clic droit et de barre des tâches. Les fenêtres de l'Explorateur ouvertes seront fermées.",
            Page = AppPage.Personnalisation,
            Risk = RiskLevel.ModifieLeSysteme,
            RunLabel = "Redémarrer",
            Confirmation = "Les fenêtres de l'Explorateur seront fermées. Attendez la fin des copies de fichiers en cours. Continuer ?",
            Run = async ctx => (await ctx.RunScript("RestartExplorer.ps1").ConfigureAwait(false)).ToActionResult("Explorateur"),
        };
    }

    public static async Task<ActionResult> RemoveClassicMenu(ActionContext ctx)
    {
        if (!await WindowsOps.RegDeleteKey(ctx, ClassicMenuKey).ConfigureAwait(false))
            return ActionResult.Failed("Le Registre a refusé la modification.");

        // On ne supprime la clé parente que si elle est vide (elle peut contenir d'autres réglages personnalisés).
        if (!ctx.Simulation)
        {
            var o = await ctx.Read(ctx.Tools.Sys32("reg.exe"), "query", ClassicMenuClsidKey, "/s").ConfigureAwait(false);
            if (o.ExitCode == 0 && IsEmptyRegQuery(o.Lines, ClassicMenuClsidKey))
                await WindowsOps.RegDeleteKey(ctx, ClassicMenuClsidKey).ConfigureAwait(false);
            else if (o.ExitCode == 0)
                ctx.Info("La clé CLSID contient d'autres données personnalisées : elle a été conservée.");
        }
        return ActionResult.Ok("Menu du clic droit de Windows 11 rétabli. Redémarrez l'Explorateur pour le voir.");
    }

    /// <summary>Vrai si « reg query /s » ne liste que la clé elle-même, sans valeur ni sous-clé.</summary>
    public static bool IsEmptyRegQuery(IReadOnlyList<string> lines, string key)
    {
        var shortKey = key.Replace(@"HKCU\", @"HKEY_CURRENT_USER\", StringComparison.OrdinalIgnoreCase)
                          .Replace(@"HKLM\", @"HKEY_LOCAL_MACHINE\", StringComparison.OrdinalIgnoreCase);
        return lines.Select(l => l.Trim()).Where(l => l.Length > 0)
            .All(l => l.Equals(shortKey, StringComparison.OrdinalIgnoreCase) || l.Equals(key, StringComparison.OrdinalIgnoreCase));
    }

    public static async Task<ActionResult> EnablePhotoViewer(ActionContext ctx)
    {
        var checks = new List<(bool, string)>();
        foreach (var ext in PhotoExtensions)
            checks.Add((await WindowsOps.RegAddString(ctx, PhotoViewerAssocKey, ext, "PhotoViewer.FileAssoc.Tiff").ConfigureAwait(false), ext));
        var r = WindowsOps.Summarize(checks, "Visionneuse de photos réactivée : choisissez-la dans la fenêtre « Applications par défaut ».");
        if (r.Status == ActionStatus.Reussi) await ctx.OpenInShell("ms-settings:defaultapps").ConfigureAwait(false);
        return r;
    }

    public static async Task<ActionResult> DisablePhotoViewer(ActionContext ctx)
    {
        var checks = new List<(bool, string)>();
        foreach (var ext in PhotoExtensions)
            checks.Add((await WindowsOps.RegDeleteValue(ctx, PhotoViewerAssocKey, ext).ConfigureAwait(false), ext));
        return WindowsOps.Summarize(checks, "Visionneuse de photos retirée des formats JPG, PNG, GIF et BMP.");
    }

    public static async Task<ActionResult> SetBootMenuPolicy(ActionContext ctx, string policy)
    {
        var o = await ctx.Exec(ctx.Tools.Sys32("bcdedit.exe"), "/set", "{current}", "bootmenupolicy", policy).ConfigureAwait(false);
        if (o.ExitCode != 0) return ActionResult.Failed("bcdedit a refusé la modification (BitLocker ou démarrage sécurisé peuvent le bloquer).");
        return ActionResult.Ok(policy == "Legacy"
            ? "F8 activé : appuyez plusieurs fois sur F8 au prochain démarrage."
            : "Démarrage standard de Windows rétabli.");
    }

    public static async Task<ActionResult> EnableEdgeQuiet(ActionContext ctx)
    {
        var checks = new List<(bool, string)>
        {
            (await WindowsOps.RegAddDword(ctx, EdgePolicyKey, "StartupBoostEnabled", 0).ConfigureAwait(false), "préchargement"),
            (await WindowsOps.RegAddDword(ctx, EdgePolicyKey, "BackgroundModeEnabled", 0).ConfigureAwait(false), "arrière-plan"),
            (await WindowsOps.RegAddDword(ctx, EdgePolicyKey, "HideFirstRunExperience", 1).ConfigureAwait(false), "premier lancement"),
            (await WindowsOps.RegAddDword(ctx, EdgeUpdatePolicyKey, "CreateDesktopShortcutDefault", 0).ConfigureAwait(false), "raccourci"),
        };
        return WindowsOps.Summarize(checks, "Edge rendu discret. Pris en compte au prochain lancement d'Edge.");
    }

    public static async Task<ActionResult> DisableEdgeQuiet(ActionContext ctx)
    {
        var checks = new List<(bool, string)>
        {
            (await WindowsOps.RegDeleteValue(ctx, EdgePolicyKey, "StartupBoostEnabled").ConfigureAwait(false), "préchargement"),
            (await WindowsOps.RegDeleteValue(ctx, EdgePolicyKey, "BackgroundModeEnabled").ConfigureAwait(false), "arrière-plan"),
            (await WindowsOps.RegDeleteValue(ctx, EdgePolicyKey, "HideFirstRunExperience").ConfigureAwait(false), "premier lancement"),
            (await WindowsOps.RegDeleteValue(ctx, EdgeUpdatePolicyKey, "CreateDesktopShortcutDefault").ConfigureAwait(false), "raccourci"),
        };
        return WindowsOps.Summarize(checks, "Réglages d'Edge rétablis.");
    }
}
