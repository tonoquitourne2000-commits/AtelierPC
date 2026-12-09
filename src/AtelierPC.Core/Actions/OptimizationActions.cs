using AtelierPC.Core.Disks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;
using AtelierPC.Core.State;

namespace AtelierPC.Core.Actions;

/// <summary>Optimisations réversibles inspirées de SSD Sentinel et System Pulse Pro.</summary>
public static class OptimizationActions
{
    public const string OptimizeDriveId = "optimiser-lecteur-systeme";
    public const string FastStartupId = "demarrage-rapide";
    public const string HibernationId = "hibernation";

    public const string SessionPowerKey = @"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Power";
    public const string PowerKey = @"HKLM\SYSTEM\CurrentControlSet\Control\Power";

    public static IEnumerable<ActionDefinition> Create()
    {
        yield return new ActionDefinition
        {
            Id = OptimizeDriveId,
            Title = "Optimiser le lecteur système",
            Description = "SSD : envoie la commande TRIM (« ReTrim ») qui maintient les performances. Disque dur : défragmentation, uniquement si sa santé SMART est bonne.",
            Page = AppPage.Maintenance,
            Risk = RiskLevel.ModifieLeSysteme,
            Cancellable = false,
            EstimatedDuration = "1 min (SSD) à 1 h (disque dur)",
            Note = "Refusé en mode labo et sur un disque en mauvais état.",
            Run = RunOptimize,
        };
        yield return new ActionDefinition
        {
            Id = FastStartupId,
            Title = "Démarrage rapide de Windows",
            Description = "Désactive le « démarrage rapide » : l'arrêt devient un vrai arrêt. Règle beaucoup de problèmes de pilotes, de mises à jour et de double démarrage.",
            Page = AppPage.Maintenance,
            Risk = RiskLevel.ModifieLeSysteme,
            RunLabel = "Désactiver",
            Run = async ctx => await WindowsOps.RegAddDword(ctx, SessionPowerKey, "HiberbootEnabled", 0).ConfigureAwait(false)
                ? ActionResult.Ok("Démarrage rapide désactivé.")
                : ActionResult.Failed("Le Registre a refusé la modification."),
            Undo = async ctx => await WindowsOps.RegAddDword(ctx, SessionPowerKey, "HiberbootEnabled", 1).ConfigureAwait(false)
                ? ActionResult.Ok("Démarrage rapide réactivé.")
                : ActionResult.Failed("Le Registre a refusé la modification."),
            UndoLabel = "Réactiver",
            ReadState = async ctx => await WindowsOps.RegQueryDword(ctx, SessionPowerKey, "HiberbootEnabled").ConfigureAwait(false) switch
            {
                0 => "Désactivé",
                null => "Inconnu",
                _ => "Activé",
            },
        };
        yield return new ActionDefinition
        {
            Id = HibernationId,
            Title = "Hibernation",
            Description = "Désactive l'hibernation et supprime le fichier hiberfil.sys (souvent plusieurs Go). Désactive aussi le démarrage rapide.",
            Page = AppPage.Maintenance,
            Risk = RiskLevel.ModifieLeSysteme,
            RunLabel = "Désactiver",
            Note = "À éviter sur un portable que le client laisse souvent en veille prolongée.",
            Run = ctx => Powercfg(ctx, "off", "Hibernation désactivée, fichier hiberfil.sys supprimé."),
            Undo = ctx => Powercfg(ctx, "on", "Hibernation réactivée."),
            UndoLabel = "Réactiver",
            ReadState = async ctx => await WindowsOps.RegQueryDword(ctx, PowerKey, "HibernateEnabled").ConfigureAwait(false) switch
            {
                0 => "Désactivée",
                null => "Inconnue",
                _ => "Activée",
            },
        };
    }

    private static async Task<ActionResult> Powercfg(ActionContext ctx, string state, string ok)
    {
        var o = await ctx.Exec(ctx.Tools.Sys32("powercfg.exe"), "/hibernate", state).ConfigureAwait(false);
        if (o.Simulated) return ActionResult.Ok("Hibernation : simulé.");
        return o.ExitCode == 0 ? ActionResult.Ok(ok) : ActionResult.Failed($"powercfg a refusé la modification (code {o.ExitCode}).");
    }

    public static async Task<ActionResult> RunOptimize(ActionContext ctx)
    {
        if (new StateStore(ctx.Paths).LoadLab(ctx.MachineName) is not null)
            return ActionResult.Failed("Mode labo actif : optimisation refusée pour ne pas toucher au disque d'un client branché.");

        var systemDrive = (Path.GetPathRoot(ctx.Tools.WindowsDir) ?? @"C:\").TrimEnd('\\');
        bool? isSsd = null;
        if (SmartService.FindSmartctl(ctx.Paths) is not null)
        {
            ctx.Step("Vérification de la santé du disque système");
            var sys = (await DiskActions.ReadHealth(ctx).ConfigureAwait(false)).FirstOrDefault(e => e.Disk?.IsProtectedSystemDisk == true);
            if (sys is not null)
            {
                isSsd = sys.Smart.IsSsd;
                if (sys.Evaluation.Health == DiskHealth.Mauvais)
                    return ActionResult.Failed("Le disque système est en mauvais état : optimisation refusée. Sauvegardez les données.");
                if (!sys.Smart.IsSsd && sys.Evaluation.Health == DiskHealth.Prudence)
                    return ActionResult.Failed("Le disque dur système montre des signes d'usure : défragmentation refusée (elle le solliciterait fortement).");
            }
        }
        else ctx.Warn("smartctl.exe absent : la santé du disque n'a pas pu être vérifiée.");

        ctx.Step($"Optimisation de {systemDrive} ({isSsd switch { true => "SSD : TRIM", false => "disque dur : défragmentation", _ => "type choisi par Windows" }})");
        // /O : l'opération adaptée au support (TRIM pour un SSD, défragmentation pour un disque dur).
        var o = await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("defrag.exe"), new[] { systemDrive, "/O", "/U", "/V" }) { Timeout = TimeSpan.FromHours(4) }, trackPercent: true).ConfigureAwait(false);
        if (o.Simulated) return ActionResult.Ok("Optimisation : simulée.");
        return o.ExitCode == 0
            ? ActionResult.Ok($"Lecteur {systemDrive} optimisé.")
            : ActionResult.Failed($"L'optimisation a échoué (code {o.ExitCode}).");
    }
}
