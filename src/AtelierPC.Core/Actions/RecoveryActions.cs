using AtelierPC.Core.Execution;
using AtelierPC.Core.Info;
using AtelierPC.Core.Model;
using AtelierPC.Core.State;

namespace AtelierPC.Core.Actions;

/// <summary>
/// Récupération de données : protège les disques du client.
/// Le mode labo sauvegarde l'état d'origine sur la clé AVANT toute modification.
/// </summary>
public static class RecoveryActions
{
    public static IEnumerable<ActionDefinition> Create()
    {
        yield return new ActionDefinition
        {
            Id = ActionIds.LabModeOn,
            Uninterruptible = true,
            Title = "Activer le mode labo",
            Description = "Désactive le montage automatique, laisse les nouveaux disques hors ligne (SAN OfflineAll), désactive le TRIM, la veille et l'arrêt des disques sur secteur.",
            Page = AppPage.Recuperation,
            Risk = RiskLevel.ModifieLeSysteme,
            RunLabel = "Activer le mode labo",
            Confirmation = "Le mode labo va modifier des réglages de Windows. L'état d'origine est sauvegardé sur la clé et pourra être restauré. Ces réglages ne remplacent pas un bloqueur d'écriture matériel. Continuer ?",
            Run = EnableLabMode,
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.LabModeOff,
            Uninterruptible = true,
            Title = "Revenir à l'état d'origine",
            Description = "Restaure exactement les réglages sauvegardés avant le mode labo.",
            Page = AppPage.Recuperation,
            Risk = RiskLevel.Sensible,
            RunLabel = "Revenir à l'état d'origine",
            Confirmation = "Débranchez d'abord les disques des clients : une fois le montage automatique réactivé, Windows pourra écrire dessus. Continuer ?",
            Run = DisableLabMode,
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.DiskReadOnlyOnline,
            Uninterruptible = true,
            Title = "Mettre en ligne en lecture seule",
            Description = "Passe le disque en lecture seule puis le met en ligne, pour lire ses fichiers sans risque d'écriture par Windows.",
            Page = AppPage.Recuperation,
            Risk = RiskLevel.ModifieLeSysteme,
            Input = ActionInputKind.Disk,
            Run = ctx => DiskCommand(ctx, "Disque mis en ligne en lecture seule.", "attributes disk set readonly", "online disk noerr"),
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.DiskOffline,
            Uninterruptible = true,
            Title = "Mettre hors ligne",
            Description = "Met le disque hors ligne : Windows ne peut plus y accéder.",
            Page = AppPage.Recuperation,
            Risk = RiskLevel.ModifieLeSysteme,
            Input = ActionInputKind.Disk,
            Run = ctx => DiskCommand(ctx, "Disque mis hors ligne.", "offline disk noerr"),
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.DiskClearReadOnly,
            Uninterruptible = true,
            Title = "Autoriser l'écriture",
            Description = "Retire l'attribut lecture seule du disque.",
            Page = AppPage.Recuperation,
            Risk = RiskLevel.Sensible,
            Input = ActionInputKind.Disk,
            Confirmation = "Windows pourra de nouveau écrire sur ce disque. À ne faire que lorsque la récupération est terminée. Continuer ?",
            Run = ctx => DiskCommand(ctx, "Écriture autorisée sur le disque.", "attributes disk clear readonly"),
        };
    }

    // --- Lecture d'état ---------------------------------------------------------

    public static Task<LabSnapshot> ReadCurrentState(ActionContext ctx) => WindowsOps.ReadLabState(ctx, ctx.Technician);

    public static async Task<List<DiskInfo>> ReadDisks(ActionContext ctx)
    {
        var r = await ctx.RunScript("Disks.ps1", readOnly: true, quiet: true).ConfigureAwait(false);
        return r.Json.Count > 0 ? DiskInfo.ListFromJson(r.Json[^1]) : new List<DiskInfo>();
    }

    // --- Mode labo -----------------------------------------------------------------

    public static async Task<ActionResult> EnableLabMode(ActionContext ctx)
    {
        var store = new StateStore(ctx.Paths);
        var existing = store.LoadLab(ctx.MachineName);
        LabSnapshot origin;
        if (existing is not null)
        {
            ctx.Info($"Mode labo déjà activé le {existing.CreatedAt:dd/MM à HH:mm} : l'état d'origine sauvegardé est conservé, les réglages sont réappliqués.");
            origin = existing;
        }
        else
        {
            ctx.Step("Sauvegarde de l'état d'origine sur la clé", 5);
            origin = await WindowsOps.ReadLabState(ctx, ctx.Technician).ConfigureAwait(false);
            if (!ctx.Simulation)
            {
                try
                {
                    store.SaveLab(origin);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    return ActionResult.Failed($"L'état d'origine n'a pas pu être sauvegardé ({ex.Message}) : rien n'a été modifié.");
                }
            }
            ctx.Ok($"État d'origine sauvegardé : montage automatique {(WindowsOps.AutomountEnabled(origin) ? "activé" : "désactivé")}, SAN {SanPolicyNames.Describe(origin.SanPolicy)}, veille {WindowsOps.DescribeSeconds(origin.StandbyAcSeconds)}.");
        }

        var checks = new List<(bool, string)>();

        ctx.Step("Montage automatique et politique SAN", 25);
        var dp = await WindowsOps.Diskpart(ctx, "automount disable", "san policy=offlineall").ConfigureAwait(false);
        checks.Add((dp.ExitCode == 0, "montage automatique / SAN"));

        ctx.Step("Désactivation du TRIM", 55);
        checks.Add((await WindowsOps.SetTrimDisabled(ctx, "NTFS", true).ConfigureAwait(false), "TRIM NTFS"));
        if (origin.TrimRefsDisabled is not null)
            checks.Add((await WindowsOps.SetTrimDisabled(ctx, "ReFS", true).ConfigureAwait(false), "TRIM ReFS"));

        ctx.Step("Veille et arrêt des disques sur secteur", 80);
        if (origin.PowerScheme is { } g)
        {
            var scheme = g.ToString();
            checks.Add((await WindowsOps.SetPowerAc(ctx, scheme, "SUB_SLEEP", "STANDBYIDLE", 0).ConfigureAwait(false), "veille"));
            checks.Add((await WindowsOps.SetPowerAc(ctx, scheme, "SUB_DISK", "DISKIDLE", 0).ConfigureAwait(false), "arrêt des disques"));
            checks.Add((await WindowsOps.ActivateScheme(ctx, scheme).ConfigureAwait(false), "application du plan d'alimentation"));
        }
        else
        {
            checks.Add((false, "veille (plan d'alimentation illisible)"));
        }

        ctx.ReportPercent(100);
        return WindowsOps.Summarize(checks, "Mode labo actif. Pensez à revenir à l'état d'origine avant de rendre le poste.");
    }

    public static async Task<ActionResult> DisableLabMode(ActionContext ctx)
    {
        var store = new StateStore(ctx.Paths);
        var snap = store.LoadLab(ctx.MachineName);
        var checks = new List<(bool, string)>();

        if (snap is null)
        {
            ctx.Warn("Aucun état d'origine sauvegardé pour ce poste : application des valeurs par défaut de Windows.");
            ctx.Step("Valeurs par défaut", 20);
            var dp = await WindowsOps.Diskpart(ctx, "san policy=onlineall", "automount enable").ConfigureAwait(false);
            checks.Add((dp.ExitCode == 0, "montage automatique / SAN"));
            checks.Add((await WindowsOps.SetTrimDisabled(ctx, "NTFS", false).ConfigureAwait(false), "TRIM NTFS"));
            var r = WindowsOps.Summarize(checks, "Valeurs par défaut de Windows appliquées (montage automatique, SAN OnlineAll, TRIM). La veille n'a pas été modifiée.");
            return r.Status == ActionStatus.Reussi ? ActionResult.Warning(r.Message) : r;
        }

        ctx.Step($"Restauration de l'état sauvegardé le {snap.CreatedAt:dd/MM à HH:mm}", 10);
        var automount = WindowsOps.AutomountEnabled(snap) ? "automount enable" : "automount disable";
        if (snap.SanPolicy == 4)
        {
            // « OfflineInternal » n'existe pas dans diskpart : restauration directe de la valeur.
            var dpa = await WindowsOps.Diskpart(ctx, automount).ConfigureAwait(false);
            checks.Add((dpa.ExitCode == 0, "montage automatique"));
            checks.Add((await WindowsOps.RegAddDword(ctx, WindowsOps.PartMgrKey, "SanPolicy", 4).ConfigureAwait(false), "politique SAN"));
        }
        else
        {
            var san = SanPolicyNames.DiskpartArgument(snap.SanPolicy);
            var dpr = await WindowsOps.Diskpart(ctx, $"san policy={san}", automount).ConfigureAwait(false);
            checks.Add((dpr.ExitCode == 0, "montage automatique / SAN"));
        }

        ctx.Step("TRIM", 50);
        if (snap.TrimNtfsDisabled is { } ntfs) checks.Add((await WindowsOps.SetTrimDisabled(ctx, "NTFS", ntfs).ConfigureAwait(false), "TRIM NTFS"));
        if (snap.TrimRefsDisabled is { } refs) checks.Add((await WindowsOps.SetTrimDisabled(ctx, "ReFS", refs).ConfigureAwait(false), "TRIM ReFS"));

        ctx.Step("Alimentation", 75);
        if (snap.PowerScheme is { } g)
        {
            var scheme = g.ToString();
            if (snap.StandbyAcSeconds is { } s) checks.Add((await WindowsOps.SetPowerAc(ctx, scheme, "SUB_SLEEP", "STANDBYIDLE", s).ConfigureAwait(false), "veille"));
            if (snap.DiskAcSeconds is { } d) checks.Add((await WindowsOps.SetPowerAc(ctx, scheme, "SUB_DISK", "DISKIDLE", d).ConfigureAwait(false), "arrêt des disques"));
            checks.Add((await WindowsOps.ActivateScheme(ctx, scheme).ConfigureAwait(false), "plan d'alimentation"));
        }

        ctx.ReportPercent(100);
        var result = WindowsOps.Summarize(checks, "État d'origine restauré : le mode labo est désactivé.");
        if (result.Status == ActionStatus.Reussi && !ctx.Simulation) store.DeleteLab(ctx.MachineName);
        else if (result.Status != ActionStatus.Reussi) ctx.Warn("L'état d'origine reste sauvegardé : vous pouvez relancer la restauration.");
        return result;
    }

    // --- Disques ------------------------------------------------------------------------

    private static async Task<ActionResult> DiskCommand(ActionContext ctx, string okMessage, params string[] commands)
    {
        if (ctx.Inputs.DiskNumber is not int n || n < 0) return ActionResult.Failed("Aucun disque sélectionné.");

        // Vérification de sécurité au moment même de l'action : jamais le disque de Windows.
        var disks = await ReadDisks(ctx).ConfigureAwait(false);
        var disk = disks.FirstOrDefault(d => d.Number == n);
        if (disk is null) return ActionResult.Failed($"Le disque {n} n'est plus détecté. Actualisez la liste.");
        if (disk.IsProtectedSystemDisk) return ActionResult.Failed($"Le disque {n} porte Windows : action refusée.");

        ctx.Step($"{disk.Describe()}");
        var all = new List<string> { $"select disk {n}" };
        all.AddRange(commands);
        var o = await WindowsOps.Diskpart(ctx, all.ToArray()).ConfigureAwait(false);
        return o.ExitCode == 0 ? ActionResult.Ok($"{okMessage} ({disk.Describe()})") : ActionResult.Failed($"diskpart a échoué (code {ExitCodes.Describe(o.ExitCode)}). Voir le journal.");
    }
}
