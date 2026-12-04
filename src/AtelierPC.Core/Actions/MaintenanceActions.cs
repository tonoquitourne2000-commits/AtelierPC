using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;
using AtelierPC.Core.State;

namespace AtelierPC.Core.Actions;

/// <summary>Maintenance : réparation, nettoyage, Windows Update, impression, alimentation.</summary>
public static class MaintenanceActions
{
    /// <summary>GUID du plan Windows « Performances élevées » (alias SCHEME_MIN).</summary>
    public static readonly Guid HighPerformanceScheme = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");

    public static IEnumerable<ActionDefinition> Create()
    {
        yield return new ActionDefinition
        {
            Id = ActionIds.RepairWindows,
            Title = "Réparer Windows",
            Description = "Analyse et répare l'image de Windows (DISM ScanHealth puis RestoreHealth), puis les fichiers système (SFC).",
            Page = AppPage.Maintenance,
            Risk = RiskLevel.ModifieLeSysteme,
            EstimatedDuration = "15 à 45 min",
            Confirmation = "La réparation peut durer jusqu'à 45 minutes et ne peut pas être interrompue sans risque. Continuer ?",
            Run = RepairWindows,
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.CleanWindows,
            Title = "Nettoyer Windows",
            Description = "Vide les fichiers temporaires, la corbeille et le cache DNS, puis nettoie les composants Windows. Ne touche pas aux documents.",
            Page = AppPage.Maintenance,
            Risk = RiskLevel.ModifieLeSysteme,
            EstimatedDuration = "5 à 20 min",
            Confirmation = "La corbeille sera vidée définitivement. Continuer ?",
            Run = CleanWindows,
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.DiskCleanupTool,
            Title = "Nettoyage de disque",
            Description = "Ouvre l'outil Windows pour choisir vous-même les éléments à nettoyer.",
            Page = AppPage.Maintenance,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Ouvrir",
            Run = async ctx =>
            {
                await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("cleanmgr.exe"), Array.Empty<string>()) { Detached = true, ReadOnly = true }).ConfigureAwait(false);
                return ActionResult.Ok("Nettoyage de disque ouvert.");
            },
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.ResetWindowsUpdate,
            Title = "Réinitialiser Windows Update",
            Description = "Arrête les services de mise à jour et renomme leurs caches (SoftwareDistribution, catroot2). Utile quand les mises à jour restent bloquées.",
            Page = AppPage.Maintenance,
            Risk = RiskLevel.Sensible,
            Note = "Redémarrage conseillé ensuite",
            Confirmation = "L'historique des mises à jour affiché par Windows sera remis à zéro (les mises à jour installées restent en place). Continuer ?",
            Run = ResetWindowsUpdate,
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.RestartSpooler,
            Title = "Redémarrer le spouleur d'impression",
            Description = "Redémarre le service d'impression. Les documents en attente sont conservés.",
            Page = AppPage.Maintenance,
            Risk = RiskLevel.ModifieLeSysteme,
            Run = async ctx =>
            {
                ctx.Step("Redémarrage du spouleur");
                bool stopped = await WindowsOps.StopService(ctx, "Spooler").ConfigureAwait(false);
                bool started = await WindowsOps.StartService(ctx, "Spooler").ConfigureAwait(false);
                return stopped && started ? ActionResult.Ok("Spouleur d'impression redémarré.") : ActionResult.Failed("Le spouleur n'a pas pu être redémarré.");
            },
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.PurgeSpooler,
            Title = "Vider la file d'impression",
            Description = "Arrête le spouleur, supprime les impressions bloquées, puis le redémarre.",
            Page = AppPage.Maintenance,
            Risk = RiskLevel.Sensible,
            Confirmation = "Tous les documents en attente d'impression seront supprimés. Continuer ?",
            Run = PurgeSpooler,
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.PerformanceProfile,
            Title = "Performances sur secteur",
            Description = "Active le plan « Performances élevées » et désactive la mise en veille et l'arrêt des disques sur secteur. Réglages d'origine sauvegardés sur la clé.",
            Page = AppPage.Maintenance,
            Risk = RiskLevel.ModifieLeSysteme,
            RunLabel = "Activer",
            Run = EnablePerformance,
            Undo = RestorePerformance,
            UndoLabel = "Rétablir",
            ReadState = async ctx => await WindowsOps.ReadActiveScheme(ctx).ConfigureAwait(false) == HighPerformanceScheme ? "Actif" : "Inactif",
        };
    }

    public static async Task<ActionResult> RepairWindows(ActionContext ctx)
    {
        var dism = ctx.Tools.Sys32("dism.exe");
        var results = new List<ActionResult>();

        ctx.Step("Étape 1/3 : DISM ScanHealth (analyse de l'image)", 0);
        var o1 = await ctx.Exec(new ProcessSpec(dism, new[] { "/Online", "/Cleanup-Image", "/ScanHealth" }) { Timeout = TimeSpan.FromHours(1) }, trackPercent: true).ConfigureAwait(false);
        results.Add(o1.Simulated ? ActionResult.Ok("ScanHealth simulé.") : ExitCodes.Dism(o1.ExitCode, "DISM ScanHealth"));

        ctx.Step("Étape 2/3 : DISM RestoreHealth (réparation de l'image)", 0);
        var o2 = await ctx.Exec(new ProcessSpec(dism, new[] { "/Online", "/Cleanup-Image", "/RestoreHealth" }) { Timeout = TimeSpan.FromHours(2) }, trackPercent: true).ConfigureAwait(false);
        results.Add(o2.Simulated ? ActionResult.Ok("RestoreHealth simulé.") : ExitCodes.Dism(o2.ExitCode, "DISM RestoreHealth"));

        ctx.Step("Étape 3/3 : SFC (vérification des fichiers système)", 0);
        var o3 = await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("sfc.exe"), new[] { "/scannow" }) { Encoding = OutputEncoding.Utf16, Timeout = TimeSpan.FromHours(1) }, trackPercent: true).ConfigureAwait(false);
        results.Add(o3.Simulated ? ActionResult.Ok("SFC simulé.") : ExitCodes.Sfc(o3.ExitCode));

        foreach (var r in results) Log(ctx, r);
        return ActionResult.Combine(results, "Windows a été analysé et réparé si nécessaire.");
    }

    public static async Task<ActionResult> CleanWindows(ActionContext ctx)
    {
        var results = new List<ActionResult>();
        long freed = 0;
        int skipped = 0;

        var dirs = new[] { ctx.Tools.TempDir, Path.Combine(ctx.Tools.WindowsDir, "Temp") }
            .Select(d => d.TrimEnd(Path.DirectorySeparatorChar)).Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var dir in dirs)
        {
            ctx.Step($"Fichiers temporaires : {dir}");
            // Les scripts d'AtelierPC et, si la clé est protégée en écriture, ses journaux sont dans %TEMP% : on les exclut.
            // %TEMP%\.net contient les bibliothèques extraites de l'exécutable AtelierPC lui-même.
            var excluded = new[] { ctx.Scripts.Directory, ctx.Paths.DataRoot, ctx.Paths.Root, Path.Combine(ctx.Tools.TempDir, ".net") };
            var r = await Task.Run(() => TempCleaner.Clean(dir, ctx.Simulation, ctx.Token, excluded), ctx.Token).ConfigureAwait(false);
            if (ctx.Simulation) ctx.MarkSimulated();
            freed += r.FreedBytes;
            skipped += r.SkippedFiles;
            ctx.Info($"{r.DeletedFiles} élément(s) {(ctx.Simulation ? "à supprimer" : "supprimé(s)")}, {r.SkippedFiles} en cours d'utilisation ignoré(s).");
        }

        ctx.Step("Corbeille");
        results.Add((await ctx.RunScript("EmptyRecycleBin.ps1").ConfigureAwait(false)).ToActionResult("Corbeille"));

        ctx.Step("Cache DNS");
        var dns = await ctx.Exec(ctx.Tools.Sys32("ipconfig.exe"), "/flushdns").ConfigureAwait(false);
        results.Add(dns.ExitCode == 0 ? ActionResult.Ok("Cache DNS vidé.") : ActionResult.Warning("Le cache DNS n'a pas pu être vidé."));

        ctx.Step("Nettoyage des composants Windows (DISM)", 0);
        var o = await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("dism.exe"), new[] { "/Online", "/Cleanup-Image", "/StartComponentCleanup" }) { Timeout = TimeSpan.FromHours(1) }, trackPercent: true).ConfigureAwait(false);
        var dismResult = o.Simulated ? ActionResult.Ok("Composants : simulé.") : ExitCodes.Dism(o.ExitCode, "Nettoyage des composants");
        // Un échec du nettoyage des composants n'empêche pas le reste d'avoir été fait.
        results.Add(dismResult.Status == ActionStatus.Echec ? ActionResult.Warning(dismResult.Message) : dismResult);

        foreach (var r in results) Log(ctx, r);
        var summary = $"{TempCleaner.FormatBytes(freed)} de fichiers temporaires {(ctx.Simulation ? "à libérer (simulation)" : "libérés")}" +
                      (skipped > 0 ? $", {skipped} fichier(s) en cours d'utilisation conservé(s)." : ".");
        var combined = ActionResult.Combine(results, "Nettoyage terminé.");
        return combined with { Message = combined.Status == ActionStatus.Reussi ? summary : $"{summary} {combined.Message}" };
    }

    public static async Task<ActionResult> ResetWindowsUpdate(ActionContext ctx)
    {
        string[] services = { "wuauserv", "bits", "cryptsvc" };
        var wasRunning = new List<string>();
        foreach (var s in services)
            if (await WindowsOps.IsServiceRunning(ctx, s).ConfigureAwait(false) == true) wasRunning.Add(s);

        var problems = new List<string>();
        var stamp = ctx.Now().ToString("yyyyMMdd_HHmmss");
        try
        {
            ctx.Step("Arrêt des services Windows Update");
            foreach (var s in services)
                if (!await WindowsOps.StopService(ctx, s).ConfigureAwait(false)) problems.Add($"arrêt de {s}");

            foreach (var (path, label) in new[]
            {
                (Path.Combine(ctx.Tools.WindowsDir, "SoftwareDistribution"), "SoftwareDistribution"),
                (Path.Combine(ctx.Tools.WindowsDir, "System32", "catroot2"), "catroot2"),
            })
            {
                ctx.Step($"Renommage de {label}");
                var target = $"{path}.AtelierPC_{stamp}";
                if (ctx.Simulation) { ctx.MarkSimulated(); ctx.Info($"[SIMULATION] {path} → {target}"); continue; }
                if (!Directory.Exists(path)) { ctx.Info($"{label} absent : rien à renommer."); continue; }
                try
                {
                    Directory.Move(path, target);
                    ctx.Ok($"{label} renommé en {Path.GetFileName(target)}.");
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    problems.Add($"renommage de {label} ({ex.Message})");
                    ctx.Error($"{label} n'a pas pu être renommé : {ex.Message}");
                }
            }
        }
        finally
        {
            ctx.Step("Redémarrage des services");
            foreach (var s in wasRunning)
                if (!await WindowsOps.StartService(ctx, s).ConfigureAwait(false)) problems.Add($"redémarrage de {s}");
        }

        return problems.Count == 0
            ? ActionResult.Ok("Windows Update réinitialisé. Redémarrez le poste avant de relancer les mises à jour.", reboot: true)
            : ActionResult.Warning($"Réinitialisation incomplète : {string.Join(", ", problems)}. Redémarrez le poste puis réessayez.");
    }

    public static async Task<ActionResult> PurgeSpooler(ActionContext ctx)
    {
        ctx.Step("Arrêt du spouleur");
        if (!await WindowsOps.StopService(ctx, "Spooler").ConfigureAwait(false))
            return ActionResult.Failed("Le spouleur n'a pas pu être arrêté : file non vidée.");

        int deleted = 0, locked = 0;
        var dir = Path.Combine(ctx.Tools.WindowsDir, "System32", "spool", "PRINTERS");
        try
        {
            ctx.Step("Suppression des impressions bloquées");
            if (Directory.Exists(dir))
            {
                foreach (var f in Directory.EnumerateFiles(dir))
                {
                    if (ctx.Simulation) { ctx.MarkSimulated(); deleted++; continue; }
                    try { File.Delete(f); deleted++; }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { locked++; }
                }
            }
        }
        finally
        {
            ctx.Step("Redémarrage du spouleur");
            await WindowsOps.StartService(ctx, "Spooler").ConfigureAwait(false);
        }

        var running = ctx.Simulation || await WindowsOps.IsServiceRunning(ctx, "Spooler").ConfigureAwait(false) == true;
        if (!running) return ActionResult.Failed($"{deleted} fichier(s) supprimé(s), mais le spouleur n'a pas redémarré.");
        return locked == 0
            ? ActionResult.Ok($"File d'impression vidée ({deleted} fichier(s)) et spouleur redémarré.")
            : ActionResult.Warning($"{deleted} fichier(s) supprimé(s), {locked} verrouillé(s).");
    }

    public static async Task<ActionResult> EnablePerformance(ActionContext ctx)
    {
        var store = new StateStore(ctx.Paths);
        var hp = HighPerformanceScheme.ToString();
        if (store.LoadPerformance(ctx.MachineName) is null)
        {
            ctx.Step("Sauvegarde des réglages d'origine");
            var snap = new PerformanceSnapshot
            {
                MachineName = ctx.MachineName,
                CreatedAt = ctx.Now(),
                PowerScheme = await WindowsOps.ReadActiveScheme(ctx).ConfigureAwait(false),
                StandbyAcSeconds = (await WindowsOps.ReadPowerSetting(ctx, hp, "SUB_SLEEP", "STANDBYIDLE").ConfigureAwait(false))?.Ac,
                DiskAcSeconds = (await WindowsOps.ReadPowerSetting(ctx, hp, "SUB_DISK", "DISKIDLE").ConfigureAwait(false))?.Ac,
            };
            if (snap.PowerScheme is null) return ActionResult.Failed("Impossible de lire le plan d'alimentation actuel : rien n'a été modifié.");
            if (!ctx.Simulation) store.SavePerformance(snap);
        }
        else
        {
            ctx.Info("Réglages d'origine déjà sauvegardés : ils sont conservés.");
        }

        ctx.Step("Application du profil Performances");
        var checks = new List<(bool, string)>
        {
            (await WindowsOps.SetPowerAc(ctx, hp, "SUB_SLEEP", "STANDBYIDLE", 0).ConfigureAwait(false), "veille sur secteur"),
            (await WindowsOps.SetPowerAc(ctx, hp, "SUB_DISK", "DISKIDLE", 0).ConfigureAwait(false), "arrêt des disques sur secteur"),
            (await WindowsOps.ActivateScheme(ctx, hp).ConfigureAwait(false), "plan Performances élevées (absent sur certains portables récents)"),
        };
        return WindowsOps.Summarize(checks, "Profil Performances activé. « Rétablir » remet les réglages d'origine.");
    }

    public static async Task<ActionResult> RestorePerformance(ActionContext ctx)
    {
        var store = new StateStore(ctx.Paths);
        var snap = store.LoadPerformance(ctx.MachineName);
        if (snap is null)
        {
            ctx.Step("Aucun réglage sauvegardé : retour au plan Équilibré");
            return await WindowsOps.ActivateScheme(ctx, "SCHEME_BALANCED").ConfigureAwait(false)
                ? ActionResult.Ok("Plan Équilibré activé (aucun réglage d'origine n'était sauvegardé pour ce poste).")
                : ActionResult.Failed("Impossible d'activer le plan Équilibré.");
        }

        ctx.Step("Restauration des réglages d'origine");
        var hp = HighPerformanceScheme.ToString();
        var checks = new List<(bool, string)>();
        if (snap.StandbyAcSeconds is { } s) checks.Add((await WindowsOps.SetPowerAc(ctx, hp, "SUB_SLEEP", "STANDBYIDLE", s).ConfigureAwait(false), "veille du plan Performances"));
        if (snap.DiskAcSeconds is { } d) checks.Add((await WindowsOps.SetPowerAc(ctx, hp, "SUB_DISK", "DISKIDLE", d).ConfigureAwait(false), "disques du plan Performances"));
        if (snap.PowerScheme is { } g) checks.Add((await WindowsOps.ActivateScheme(ctx, g.ToString()).ConfigureAwait(false), "plan d'origine"));

        var result = WindowsOps.Summarize(checks, "Réglages d'alimentation d'origine rétablis.");
        if (result.Status == ActionStatus.Reussi && !ctx.Simulation) store.DeletePerformance(ctx.MachineName);
        return result;
    }

    private static void Log(ActionContext ctx, ActionResult r)
    {
        if (r.Status == ActionStatus.Reussi) ctx.Ok(r.Message);
        else if (r.Status == ActionStatus.ReussiAvecAvertissements) ctx.Warn(r.Message);
        else if (r.Status == ActionStatus.Echec) ctx.Error(r.Message);
    }
}
