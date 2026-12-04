using AtelierPC.Core.Execution;
using AtelierPC.Core.Info;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;

namespace AtelierPC.Core.Actions;

/// <summary>Diagnostic : uniquement de la lecture, jamais de réparation ni de CHKDSK.</summary>
public static class DiagnosticActions
{
    public static IEnumerable<ActionDefinition> Create()
    {
        yield return new ActionDefinition
        {
            Id = ActionIds.FullReport,
            Title = "Rapport complet",
            Description = "Système, disques et fiabilité, périphériques en erreur, pilotes, services, réseau, USB, erreurs des 7 derniers jours et logiciels installés. Enregistré sur la clé.",
            Page = AppPage.Diagnostic,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Générer",
            EstimatedDuration = "1 à 3 min",
            Run = async ctx =>
            {
                var dir = ctx.Paths.ReportFolder(ctx.MachineName, ctx.Now());
                var sub = Path.Combine(dir, $"Diagnostic_{ctx.Now():HHmmss}");
                var r = await ctx.RunScript("DiagnosticReport.ps1", new[] { "-OutDir", sub }, readOnly: true, timeout: TimeSpan.FromMinutes(15)).ConfigureAwait(false);
                return r.ToActionResult("Rapport") with { OutputPath = sub };
            },
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.DiskHealth,
            Title = "Santé des disques",
            Description = "État, usure, température et erreurs de chaque disque. Aucun CHKDSK ni test de surface.",
            Page = AppPage.Diagnostic,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Analyser",
            Run = async ctx => (await ctx.RunScript("DiskHealth.ps1", readOnly: true).ConfigureAwait(false)).ToActionResult("Santé des disques"),
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.NetworkTest,
            Title = "Réseau et Internet",
            Description = "Cartes réseau, passerelle détectée automatiquement, Internet, DNS et accès HTTPS.",
            Page = AppPage.Diagnostic,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Tester",
            Run = async ctx => (await ctx.RunScript("NetworkTest.ps1", readOnly: true).ConfigureAwait(false)).ToActionResult("Test réseau"),
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.BatteryReports,
            Title = "Batterie et énergie",
            Description = "Rapports Windows de batterie, d'efficacité énergétique (1 minute de mesure) et de mise en veille, enregistrés sur la clé.",
            Page = AppPage.Diagnostic,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Générer",
            EstimatedDuration = "environ 1 min 30",
            Run = BatteryReports,
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.RecentErrors,
            Title = "Erreurs système récentes",
            Description = "Erreurs et évènements critiques des 7 derniers jours, regroupés par origine.",
            Page = AppPage.Diagnostic,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Afficher",
            Run = async ctx => (await ctx.RunScript("RecentErrors.ps1", readOnly: true).ConfigureAwait(false)).ToActionResult("Erreurs récentes"),
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.BitLockerStatus,
            Title = "État BitLocker",
            Description = "Affiche l'état du chiffrement de chaque lecteur.",
            Page = AppPage.Diagnostic,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Afficher",
            Run = async ctx =>
            {
                var o = await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("manage-bde.exe"), new[] { "-status" }) { ReadOnly = true }).ConfigureAwait(false);
                return o.ExitCode == 0 ? ActionResult.Ok("État BitLocker affiché dans le journal.") : ActionResult.Warning("BitLocker n'est pas disponible sur cette édition de Windows.");
            },
        };
        yield return new ActionDefinition
        {
            Id = ActionIds.BitLockerKeys,
            Title = "Clés de récupération BitLocker",
            Description = "Affiche à l'écran les clés de récupération présentes sur ce poste. Elles ne sont jamais enregistrées dans les journaux.",
            Page = AppPage.Diagnostic,
            Risk = RiskLevel.Sensible,
            RunLabel = "Afficher les clés",
            Confirmation = "Les clés de récupération BitLocker vont s'afficher à l'écran. Assurez-vous que personne d'autre ne les voit. Continuer ?",
            Run = ShowBitLockerKeys,
        };
    }

    public static async Task<ActionResult> BatteryReports(ActionContext ctx)
    {
        var dir = ctx.Paths.ReportFolder(ctx.MachineName, ctx.Now());
        var stamp = ctx.Now().ToString("HHmmss");
        var powercfg = ctx.Tools.Sys32("powercfg.exe");
        var results = new List<ActionResult>();

        ctx.Step("Rapport de batterie", 0);
        var battery = Path.Combine(dir, $"Batterie_{stamp}.html");
        var o1 = await ctx.Exec(new ProcessSpec(powercfg, new[] { "/batteryreport", "/output", battery }) { ReadOnly = true }).ConfigureAwait(false);
        results.Add(o1.ExitCode == 0 ? ActionResult.Ok("Rapport de batterie créé.") : ActionResult.Warning("Rapport de batterie indisponible (poste sans batterie ?)."));

        ctx.Step("Mesure énergétique (60 secondes)", 20);
        var energy = Path.Combine(dir, $"Energie_{stamp}.html");
        var o2 = await ctx.Exec(new ProcessSpec(powercfg, new[] { "/energy", "/duration", "60", "/output", energy }) { ReadOnly = true, Timeout = TimeSpan.FromMinutes(5) }).ConfigureAwait(false);
        // powercfg /energy renvoie un code non nul dès qu'il signale des anomalies : le rapport existe quand même.
        results.Add(File.Exists(energy) || o2.ExitCode == 0
            ? (o2.ExitCode == 0 ? ActionResult.Ok("Rapport énergétique créé.") : ActionResult.Warning("Rapport énergétique créé : des anomalies y sont signalées."))
            : ActionResult.Warning("Rapport énergétique non créé."));

        ctx.Step("Étude de la mise en veille", 90);
        var sleep = Path.Combine(dir, $"Veille_{stamp}.html");
        var o3 = await ctx.Exec(new ProcessSpec(powercfg, new[] { "/sleepstudy", "/output", sleep }) { ReadOnly = true }).ConfigureAwait(false);
        if (o3.ExitCode == 0) results.Add(ActionResult.Ok("Étude de veille créée."));
        else ctx.Info("Étude de la mise en veille indisponible sur ce poste (veille moderne non prise en charge).");

        ctx.ReportPercent(100);
        return ActionResult.Combine(results, "Rapports batterie et énergie créés.") with { OutputPath = dir };
    }

    public static async Task<ActionResult> ShowBitLockerKeys(ActionContext ctx)
    {
        var r = await ctx.RunScript("BitLockerKeys.ps1", readOnly: true, quiet: true).ConfigureAwait(false);
        if (r.Result is { Status: "FAIL" } f) return ActionResult.Failed(f.Text);
        var keys = r.Json.SelectMany(RecoveryKeyInfo.ListFromJson)
            .Where(k => !string.IsNullOrWhiteSpace(k.RecoveryPassword)).ToList();
        foreach (var k in keys) Redactor.RegisterSecret(k.RecoveryPassword!);
        if (keys.Count == 0) return ActionResult.Warning("Aucune clé de récupération sur ce poste. Cherchez-la dans le compte Microsoft du client, Entra ID / Active Directory ou une sauvegarde papier.");
        return ActionResult.Ok($"{keys.Count} clé(s) de récupération affichée(s) à l'écran (non journalisées).") with { Data = keys };
    }
}
