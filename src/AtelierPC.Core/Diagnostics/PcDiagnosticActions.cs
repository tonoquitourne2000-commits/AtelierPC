using AtelierPC.Core.Bench;
using AtelierPC.Core.Config;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Info;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Core.Reports;

namespace AtelierPC.Core.Diagnostics;

/// <summary>Résultat du diagnostic complet, transmis à l'interface.</summary>
public sealed record DiagnosticOutcome(DiagnosticData Data, IReadOnlyList<CheckItem> Checks, PcScoreResult Score, IReadOnlyList<DiskHealthEntry> Disks);

/// <summary>Diagnostic complet (façon UserDiag), note du PC, clé du BIOS et programmes au démarrage.</summary>
public static class PcDiagnosticActions
{
    public const string FullDiagnosticId = "diagnostic-complet";
    public const string OemKeyId = "cle-windows-bios";
    public const string StartupListId = "demarrage-lister";
    public const string StartupSetId = "demarrage-modifier";

    public static IEnumerable<ActionDefinition> Create()
    {
        yield return new ActionDefinition
        {
            Id = FullDiagnosticId,
            Title = "Diagnostic complet et note du PC",
            Description = "Passe en revue Windows, la stabilité, la sécurité, le matériel, les disques (SMART), la batterie et le réseau, calcule la note du PC sur 100 et crée un rapport HTML à remettre au client.",
            Page = AppPage.Diagnostic,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Lancer le diagnostic",
            EstimatedDuration = "1 à 3 min",
            Note = "Lecture seule. Pour une note complète, lancez aussi les tests (page Tests et benchmarks).",
            Run = RunFullDiagnostic,
        };
        yield return new ActionDefinition
        {
            Id = OemKeyId,
            Title = "Clé Windows du BIOS",
            Description = "Affiche la clé de produit Windows inscrite par le fabricant dans le BIOS/UEFI (PC vendus avec Windows), utile pour réinstaller ou réactiver.",
            Page = AppPage.Diagnostic,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Afficher",
            Note = "Affichée à l'écran uniquement, jamais écrite dans le journal.",
            Run = RunOemKey,
        };
        yield return new ActionDefinition
        {
            Id = StartupListId,
            Title = "Programmes au démarrage",
            Description = "Liste les programmes lancés avec Windows.",
            Page = AppPage.Maintenance,
            Risk = RiskLevel.SansRisque,
            HiddenFromCards = true,
            Run = RunStartupList,
        };
        yield return new ActionDefinition
        {
            Id = StartupSetId,
            Title = "Programme au démarrage",
            Description = "Active ou désactive un programme au démarrage, comme le Gestionnaire des tâches (réversible).",
            Page = AppPage.Maintenance,
            Risk = RiskLevel.ModifieLeSysteme,
            HiddenFromCards = true,
            Run = RunStartupSet,
        };
    }

    // --- Diagnostic complet ----------------------------------------------------------

    public static async Task<ActionResult> RunFullDiagnostic(ActionContext ctx)
    {
        ctx.Step("Relevé du système", 5);
        var script = await ctx.RunScript("FullDiagnostic.ps1", readOnly: true, quiet: true, timeout: TimeSpan.FromMinutes(10)).ConfigureAwait(false);
        var data = script.Json.Count > 0 ? DiagnosticData.FromJson(script.Json[^1]) : null;
        if (data is null) return ActionResult.Failed("Le relevé du système a échoué : " + (script.Errors.LastOrDefault() ?? "aucune donnée reçue."));

        ctx.Step("Santé des disques", 60);
        List<DiskHealthEntry> disks = new();
        IReadOnlyList<DiskHealthLine> diskLines;
        if (SmartService.FindSmartctl(ctx.Paths) is not null)
        {
            disks = await DiskActions.ReadHealth(ctx).ConfigureAwait(false);
            var summary = DiskActions.ToSummary(disks, ctx.Now());
            JsonStore.Save(DiskActions.SummaryFile(ctx.Paths, ctx.MachineName), summary);
            diskLines = summary.Disks;
        }
        else
        {
            ctx.Warn("smartctl.exe absent de la clé : santé des disques non évaluée.");
            diskLines = Array.Empty<DiskHealthLine>();
        }

        ctx.Step("Analyse et calcul de la note", 85);
        var now = ctx.Now();
        var bench = new BenchStore(ctx.Paths).Load(ctx.MachineName);
        var checks = DiagnosticAnalyzer.Analyze(data, diskLines, bench, ctx.Inputs.CpuTemperatureC, ctx.Inputs.GpuTemperatureC, now);
        var score = PcScoreCalculator.Compute(data, diskLines, bench, ctx.Inputs.CpuTemperatureC, now, ctx.MachineName);
        new ScoreStore(ctx.Paths).Save(score);

        foreach (var c in checks.Where(c => c.Status is CheckStatus.Attention or CheckStatus.Probleme))
        {
            var line = $"{c.Title} : {c.Detail}";
            if (c.Status == CheckStatus.Probleme) ctx.Error(line); else ctx.Warn(line);
        }
        ctx.Ok($"Note du PC : {score.Total}/100 ({score.Grade}).");

        string? path = null;
        try
        {
            path = SaveReport(ctx, data, checks, score, disks, bench, now);
            ctx.Info($"Rapport : {path}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ctx.Warn($"Rapport non enregistré : {ex.Message}");
        }

        int problems = checks.Count(c => c.Status == CheckStatus.Probleme);
        int warnings = checks.Count(c => c.Status == CheckStatus.Attention);
        var msg = $"Note {score.Total}/100 ({score.Grade}) · {problems} problème(s), {warnings} point(s) d'attention.";
        var result = problems + warnings == 0 ? ActionResult.Ok(msg) : ActionResult.Warning(msg);
        return result with { Data = new DiagnosticOutcome(data, checks, score, disks), OutputPath = path };
    }

    public static string SaveReport(ActionContext ctx, DiagnosticData d, IReadOnlyList<CheckItem> checks, PcScoreResult score, IReadOnlyList<DiskHealthEntry> disks, BenchResults? bench, DateTime now)
    {
        var subtitle = $"{ctx.MachineName}{(string.IsNullOrWhiteSpace(d.Manufacturer) ? "" : $" · {d.Manufacturer} {d.Model}")} · technicien : {ctx.Technician}";
        var html = new HtmlReport("Diagnostic complet du PC", subtitle, ctx.Settings.Brand.Company);
        html.Score(score.Total, score.Grade, score.Comment + (score.UsedBenchmarks ? "" : " (performances estimées d'après le matériel : tests non lancés)"));

        html.Section("Détail de la note");
        html.Table(new[] { "Catégorie", "Points", "Détail" },
            score.Categories.Where(c => c.Max > 0).Select(c => ((IReadOnlyList<string>)new[] { c.Name, $"{c.Points:0.#} / {c.Max:0}", string.Join(" · ", c.Details) },
                (CheckStatus?)(c.Percent >= 80 ? CheckStatus.Ok : c.Percent >= 50 ? CheckStatus.Attention : CheckStatus.Probleme))));

        if (score.Recommendations.Count > 0)
        {
            html.Section("Recommandations");
            html.Checks(score.Recommendations.Select(r => new CheckItem("Conseil", r, CheckStatus.Info, string.Empty)));
        }

        foreach (var group in checks.GroupBy(c => c.Category))
        {
            html.Section(group.Key);
            html.Checks(group.OrderByDescending(c => c.Status));
        }

        html.Section("Fiche du poste");
        html.KeyValues(new (string, string?)[]
        {
            ("Nom", ctx.MachineName),
            ("Fabricant / modèle", $"{d.Manufacturer} {d.Model}".Trim()),
            ("Windows", $"{d.OsCaption} {d.OsDisplayVersion} (build {d.OsBuild})"),
            ("Installé le", d.InstallDate),
            ("Processeur", d.CpuName),
            ("Mémoire", d.RamGb is double r ? $"{r:0.#} Go" : null),
            ("Carte(s) graphique(s)", string.Join(" · ", d.Gpus.Select(g => g.Name))),
            ("Mode de démarrage", d.Uefi switch { true => "UEFI", false => "BIOS hérité", _ => null }),
            ("Plan d'alimentation", d.PowerPlan),
        });

        if (disks.Count > 0) DiskActions.AppendSmart(html, disks);

        var path = Path.Combine(ctx.Paths.ReportFolder(ctx.MachineName, now), $"Diagnostic_complet_{now:HHmm}.html");
        return html.Save(path, now);
    }

    // --- Clé du BIOS ---------------------------------------------------------------

    private sealed class OemKeyJson
    {
        public string? Key { get; set; }
        public string? Description { get; set; }
    }

    public static async Task<ActionResult> RunOemKey(ActionContext ctx)
    {
        var r = await ctx.RunScript("OemKey.ps1", readOnly: true, quiet: true).ConfigureAwait(false);
        OemKeyJson? k = null;
        if (r.Json.Count > 0)
        {
            try { k = System.Text.Json.JsonSerializer.Deserialize<OemKeyJson>(r.Json[^1], Config.JsonStore.Options); }
            catch (System.Text.Json.JsonException) { }
        }
        if (k?.Key is { Length: > 0 } key)
        {
            Redactor.RegisterSecret(key);
            var item = new RecoveryKeyInfo { MountPoint = "Clé Windows du fabricant", KeyProtectorId = string.IsNullOrWhiteSpace(k.Description) ? "Clé OEM (BIOS/UEFI)" : k.Description, RecoveryPassword = key };
            return ActionResult.Ok("Clé du fabricant affichée à l'écran (non journalisée).") with { Data = new List<RecoveryKeyInfo> { item } };
        }
        return r.ToActionResult("Clé Windows du BIOS");
    }

    // --- Programmes au démarrage ----------------------------------------------------

    public static async Task<ActionResult> RunStartupList(ActionContext ctx)
    {
        var r = await ctx.RunScript("Startup.ps1", new[] { "-Mode", "list" }, readOnly: true, quiet: true).ConfigureAwait(false);
        if (r.Json.Count == 0) return ActionResult.Failed("Lecture des programmes au démarrage impossible" + (r.Errors.Count > 0 ? " : " + r.Errors[^1] : "."));
        var items = StartupItem.ListFromJson(r.Json[^1]);
        return ActionResult.Ok($"{items.Count} programme(s) au démarrage, dont {items.Count(i => i.Enabled)} actif(s).") with { Data = items };
    }

    public static async Task<ActionResult> RunStartupSet(ActionContext ctx)
    {
        if (ctx.Inputs.StartupItem is not { } item || !StartupItem.KnownLocations.Contains(item.Location) || string.IsNullOrWhiteSpace(item.Name))
            return ActionResult.Failed("Aucun programme sélectionné.");
        // L'interface transmet l'état voulu dans Enabled.
        ctx.Step($"{(item.Enabled ? "Activation" : "Désactivation")} de « {item.Name} » au démarrage");
        var r = await ctx.RunScript("Startup.ps1", new[] { "-Mode", "set", "-Location", item.Location, "-Name", item.Name, "-Enable", item.Enabled ? "1" : "0" }).ConfigureAwait(false);
        return r.ToActionResult("Programme au démarrage");
    }
}
