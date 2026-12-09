using System.Text.RegularExpressions;
using AtelierPC.Core.Config;
using AtelierPC.Core.Diagnostics;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Core.Reports;

namespace AtelierPC.Core.Actions;

/// <summary>Valeurs de la stratégie Windows Update avant modification, pour pouvoir les remettre.</summary>
public sealed class UpgradePolicySnapshot
{
    public string MachineName { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public uint? TargetReleaseVersion { get; set; }
    public string? ProductVersion { get; set; }
    public string? TargetReleaseVersionInfo { get; set; }
}

/// <summary>Résultat de la vérification Windows 11.</summary>
public sealed record UpgradeCheck(Win11Info Info, IReadOnlyList<CheckItem> Checks, bool Compatible, string Path);

/// <summary>
/// Mise à niveau de Windows par Windows Update, en fixant la version cible
/// (stratégie « TargetReleaseVersion » documentée par Microsoft). Aucune exigence matérielle n'est contournée.
/// </summary>
public static partial class UpgradeActions
{
    public const string CheckId = "windows-compatibilite";
    public const string UpgradeId = "windows-mettre-a-niveau";
    public const string AssistantId = "windows-assistant";

    public const string PolicyKey = @"HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
    public const string DownloadPage = "https://www.microsoft.com/fr-fr/software-download/windows11";
    public const double MinFreeGb = 20;

    public static IEnumerable<ActionDefinition> Create()
    {
        yield return new ActionDefinition
        {
            Id = CheckId,
            Title = "Compatibilité et version de Windows",
            Description = "Vérifie la version installée et les exigences de Windows 11 (TPM 2.0, démarrage sécurisé, UEFI, mémoire, disque, processeur selon l'évaluation de Windows) et indique le chemin de mise à niveau.",
            Page = AppPage.Preparation,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Vérifier",
            Run = RunCheck,
        };
        yield return new ActionDefinition
        {
            Id = UpgradeId,
            Title = "Mettre à niveau Windows",
            Description = "Demande à Windows Update la version cible choisie dans les paramètres (ex. 23H2 → 26H2, ou Windows 10 → 11 si le PC est compatible), puis lance la recherche et l'installation.",
            Page = AppPage.Preparation,
            Risk = RiskLevel.Sensible,
            NeedsInternet = true,
            RunLabel = "Mettre à niveau",
            Confirmation = "La mise à niveau télécharge plusieurs Go et redémarre le PC plusieurs fois (30 min à 2 h). Sauvegardez les données du client et branchez le chargeur. Continuer ?",
            EstimatedDuration = "30 min à 2 h",
            Note = "Pensez à « Retirer la cible » une fois la mise à niveau terminée, sinon Windows restera bloqué sur cette version.",
            Run = RunUpgrade,
            Undo = RemoveTarget,
            UndoLabel = "Retirer la cible",
            ReadState = ReadTarget,
        };
        yield return new ActionDefinition
        {
            Id = AssistantId,
            Title = "Outils de mise à niveau Microsoft",
            Description = "Ouvre la page officielle de téléchargement de Windows 11 (Assistant d'installation, outil de création de média, image ISO) et la page Windows Update.",
            Page = AppPage.Preparation,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Ouvrir",
            NeedsInternet = true,
            Run = async ctx =>
            {
                await ctx.OpenInShell("ms-settings:windowsupdate").ConfigureAwait(false);
                await ctx.OpenInShell(DownloadPage).ConfigureAwait(false);
                return ActionResult.Ok("Pages Windows Update et téléchargement de Windows 11 ouvertes.");
            },
        };
    }

    // --- Versions -------------------------------------------------------------------

    [GeneratedRegex(@"^(\d{2})H([12])$", RegexOptions.IgnoreCase)]
    private static partial Regex VersionPattern();

    /// <summary>« 23H2 » → 232, « 24H1 » → 241. Null si le format est inconnu (ex. « 2009 » de Windows 10 20H2).</summary>
    public static int? VersionRank(string? v)
    {
        if (v is null) return null;
        var m = VersionPattern().Match(v.Trim());
        return m.Success ? int.Parse(m.Groups[1].Value) * 10 + int.Parse(m.Groups[2].Value) : null;
    }

    /// <summary>Décrit le chemin de mise à niveau vers <paramref name="target"/>.</summary>
    public static string DescribePath(Win11Info i, string target)
    {
        if (i.IsWindows11 != true)
            return $"Windows 10 → Windows 11 {target} : mise à niveau complète (environ 4 Go, 1 à 2 h). Les fichiers et applications sont conservés.";
        var cur = VersionRank(i.DisplayVersion);
        var tgt = VersionRank(target);
        if (cur is not null && tgt is not null && cur >= tgt)
            return $"Windows 11 {i.DisplayVersion} : déjà à la version {target} ou plus récente.";
        // 24H2 et versions suivantes partagent la même base : passage par un petit « package d'activation ».
        if (i.Build is >= 26100)
            return $"Windows 11 {i.DisplayVersion} → {target} : petit package d'activation (quelques minutes, un redémarrage).";
        return $"Windows 11 {i.DisplayVersion} → {target} : mise à jour de fonctionnalités complète (environ 4 Go, 1 h environ).";
    }

    public static bool IsUpToDate(Win11Info i, string target) =>
        i.IsWindows11 == true && VersionRank(i.DisplayVersion) is int c && VersionRank(target) is int t && c >= t;

    public static string ExplainRedReason(string reason)
    {
        var parts = reason.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).Distinct();
        return string.Join(", ", parts.Select(p => p.ToLowerInvariant() switch
        {
            "cpufms" or "cpumodel" or "cpu" => "processeur non pris en charge",
            "tpm" => "puce TPM 2.0 absente ou désactivée",
            "uefisecureboot" or "secureboot" => "démarrage sécurisé indisponible",
            "memory" or "ram" => "mémoire insuffisante",
            "systemdrivesize" or "disksize" => "disque système trop petit",
            "cpucores" => "pas assez de cœurs",
            "cpufrequency" => "processeur trop lent",
            "sse42" or "popcnt" => "instructions processeur manquantes (SSE4.2/POPCNT)",
            _ => p,
        }));
    }

    public static UpgradeCheck Evaluate(Win11Info i, string target)
    {
        var checks = new List<CheckItem>();
        const string C = "Windows 11";
        void Add(string t, CheckStatus s, string d, string? a = null) => checks.Add(new CheckItem(C, t, s, d, a));

        Add("Version installée", CheckStatus.Info, $"{i.OsCaption} {i.DisplayVersion} (build {i.Build}{(i.Ubr is > 0 ? "." + i.Ubr : "")})");
        Add("Processeur 64 bits, 2 cœurs, 1 GHz", i.Cpu64 == false || i.CpuCores is < 2 || i.CpuMhz is > 0 and < 1000 ? CheckStatus.Probleme : CheckStatus.Ok,
            $"{i.CpuName} · {i.CpuCores} cœurs · {(i.CpuMhz ?? 0) / 1000.0:0.0#} GHz");
        Add("Mémoire (4 Go)", i.RamGb is < 3.5 ? CheckStatus.Probleme : CheckStatus.Ok, $"{i.RamGb:0.#} Go");
        Add("Disque système (64 Go)", i.SystemDriveGb is < 60 ? CheckStatus.Probleme : CheckStatus.Ok, $"{i.SystemDriveGb:0} Go");
        Add("Espace libre (20 Go pour la mise à niveau)", i.SystemFreeGb is < MinFreeGb ? CheckStatus.Attention : CheckStatus.Ok, $"{i.SystemFreeGb:0} Go libres",
            i.SystemFreeGb is < MinFreeGb ? "Libérer de l'espace avant la mise à niveau." : null);
        Add("Démarrage UEFI", i.Uefi == true ? CheckStatus.Ok : CheckStatus.Probleme, i.Uefi == true ? "UEFI" : "BIOS hérité",
            i.Uefi == true ? null : "Convertir le disque en GPT (mbr2gpt) puis passer l'UEFI en mode UEFI : intervention avancée.");
        Add("Démarrage sécurisé", i.SecureBootCapable == true ? CheckStatus.Ok : CheckStatus.Probleme,
            i.SecureBootEnabled == true ? "Actif" : i.SecureBootCapable == true ? "Pris en charge (désactivé)" : "Non pris en charge");
        bool tpm2 = i.TpmPresent == true && (i.TpmVersion ?? "").StartsWith('2');
        Add("Puce TPM 2.0", tpm2 ? CheckStatus.Ok : CheckStatus.Probleme,
            i.TpmPresent == true ? $"TPM {i.TpmVersion}" : "Aucune puce TPM détectée",
            tpm2 ? null : "Activer le TPM (Intel PTT / AMD fTPM) dans l'UEFI si le processeur le permet.");

        var red = i.Appraiser.Where(a => string.Equals(a.UpgEx, "Red", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(a.RedReason) && !string.Equals(a.RedReason, "None", StringComparison.OrdinalIgnoreCase)).ToList();
        if (i.Appraiser.Count == 0)
            Add("Évaluation de Windows", CheckStatus.Info, "Windows n'a pas encore évalué ce PC (le processeur n'est pas vérifié par AtelierPC).",
                "Liste officielle des processeurs : Intel 8e génération et plus, AMD Ryzen 2000 et plus (sauf exceptions).");
        else if (red.Count > 0)
            Add("Évaluation de Windows", CheckStatus.Probleme, "Windows juge ce PC incompatible : " + string.Join(" ; ", red.Select(r => ExplainRedReason(r.RedReason!)).Distinct()));
        else
            Add("Évaluation de Windows", CheckStatus.Ok, "Windows ne signale aucun blocage.");

        bool compatible = i.IsWindows11 == true || checks.All(c => c.Status != CheckStatus.Probleme);
        return new UpgradeCheck(i, checks, compatible, DescribePath(i, target));
    }

    public static async Task<Win11Info?> ReadInfo(ActionContext ctx)
    {
        var r = await ctx.RunScript("Win11Check.ps1", readOnly: true, quiet: true).ConfigureAwait(false);
        return r.Json.Count > 0 ? Win11Info.FromJson(r.Json[^1]) : null;
    }

    public static async Task<ActionResult> RunCheck(ActionContext ctx)
    {
        ctx.Step("Vérification de la compatibilité");
        var info = await ReadInfo(ctx).ConfigureAwait(false);
        if (info is null) return ActionResult.Failed("Lecture des informations Windows impossible.");
        var target = ctx.Settings.Windows.TargetVersion;
        var check = Evaluate(info, target);
        foreach (var c in check.Checks)
        {
            var line = $"{c.Title} : {c.Detail}";
            switch (c.Status)
            {
                case CheckStatus.Probleme: ctx.Error(line); break;
                case CheckStatus.Attention: ctx.Warn(line); break;
                default: ctx.Info(line); break;
            }
        }
        ctx.Info(check.Path);
        var msg = info.IsWindows11 == true
            ? check.Path
            : check.Compatible ? $"Compatible Windows 11. {check.Path}" : "PC non compatible Windows 11 (voir le détail dans le journal). AtelierPC ne contourne pas ces exigences.";
        var res = check.Compatible && check.Checks.All(c => c.Status != CheckStatus.Attention) ? ActionResult.Ok(msg) : ActionResult.Warning(msg);
        return res with { Data = check };
    }

    // --- Mise à niveau ----------------------------------------------------------------

    private static string SnapshotFile(ActionContext ctx) => Path.Combine(ctx.Paths.StateDir, $"{FileLogSink.SafeName(ctx.MachineName)}_windows_cible.json");

    public static async Task<string?> ReadTarget(ActionContext ctx)
    {
        var on = await WindowsOps.RegQueryDword(ctx, PolicyKey, "TargetReleaseVersion").ConfigureAwait(false);
        if (on != 1) return "Aucune cible";
        var v = await WindowsOps.RegQueryString(ctx, PolicyKey, "TargetReleaseVersionInfo").ConfigureAwait(false);
        var p = await WindowsOps.RegQueryString(ctx, PolicyKey, "ProductVersion").ConfigureAwait(false);
        return $"Cible : {p ?? "Windows"} {v}".Trim();
    }

    public static async Task<ActionResult> RunUpgrade(ActionContext ctx)
    {
        var target = ctx.Settings.Windows.TargetVersion;
        ctx.Step("Vérification de la compatibilité", 5);
        var info = await ReadInfo(ctx).ConfigureAwait(false);
        if (info is null) return ActionResult.Failed("Lecture des informations Windows impossible.");
        var check = Evaluate(info, target);
        if (!check.Compatible)
            return ActionResult.Failed("Ce PC ne remplit pas les conditions de Windows 11 : " +
                string.Join(", ", check.Checks.Where(c => c.Status == CheckStatus.Probleme).Select(c => c.Title)) + ". AtelierPC ne contourne pas ces exigences.");
        if (IsUpToDate(info, target)) return ActionResult.Ok($"Windows 11 {info.DisplayVersion} : déjà à la version {target} ou plus récente.");
        if (info.SystemFreeGb is < MinFreeGb)
            return ActionResult.Failed($"Espace libre insuffisant sur le lecteur système ({info.SystemFreeGb:0} Go, {MinFreeGb:0} Go nécessaires). Nettoyez d'abord Windows.");
        ctx.Info(check.Path);

        // Sauvegarde des valeurs actuelles (une seule fois : la première sauvegarde est la bonne).
        var snapFile = SnapshotFile(ctx);
        if (!File.Exists(snapFile))
        {
            var snap = new UpgradePolicySnapshot
            {
                MachineName = ctx.MachineName,
                Date = ctx.Now(),
                TargetReleaseVersion = await WindowsOps.RegQueryDword(ctx, PolicyKey, "TargetReleaseVersion").ConfigureAwait(false),
                ProductVersion = await WindowsOps.RegQueryString(ctx, PolicyKey, "ProductVersion").ConfigureAwait(false),
                TargetReleaseVersionInfo = await WindowsOps.RegQueryString(ctx, PolicyKey, "TargetReleaseVersionInfo").ConfigureAwait(false),
            };
            if (!ctx.Simulation) JsonStore.Save(snapFile, snap);
        }

        ctx.Step($"Version cible : Windows 11 {target}", 15);
        bool ok = await WindowsOps.RegAddString(ctx, PolicyKey, "ProductVersion", "Windows 11").ConfigureAwait(false)
               && await WindowsOps.RegAddDword(ctx, PolicyKey, "TargetReleaseVersion", 1).ConfigureAwait(false)
               && await WindowsOps.RegAddString(ctx, PolicyKey, "TargetReleaseVersionInfo", target).ConfigureAwait(false);
        if (!ok) return ActionResult.Failed("Le Registre a refusé la stratégie de version cible.");

        ctx.Step("Recherche et installation par Windows Update", 25);
        var wu = await PreparationActions.RunWindowsUpdate(ctx).ConfigureAwait(false);
        await ctx.OpenInShell("ms-settings:windowsupdate").ConfigureAwait(false);

        var follow = $"Version cible {target} configurée. Si la mise à niveau n'apparaît pas encore, cliquez sur « Rechercher des mises à jour » dans Windows Update (ouvert). Une fois en {target}, utilisez « Retirer la cible ».";
        return wu.Status switch
        {
            ActionStatus.Echec => ActionResult.Warning($"{follow} Windows Update a signalé : {wu.Message}"),
            ActionStatus.Annule => wu,
            _ => new ActionResult(wu.Status, $"{wu.Message} {follow}", wu.RebootRequired),
        };
    }

    public static async Task<ActionResult> RemoveTarget(ActionContext ctx)
    {
        var snapFile = SnapshotFile(ctx);
        UpgradePolicySnapshot? snap = null;
        if (File.Exists(snapFile))
        {
            var r = JsonStore.Load<UpgradePolicySnapshot>(snapFile, () => null!);
            if (r.Error is null) snap = r.Value;
        }

        var checks = new List<(bool, string)>();
        async Task RestoreDword(string name, uint? value) =>
            checks.Add((value is uint v ? await WindowsOps.RegAddDword(ctx, PolicyKey, name, v).ConfigureAwait(false) : await WindowsOps.RegDeleteValue(ctx, PolicyKey, name).ConfigureAwait(false), name));
        async Task RestoreString(string name, string? value) =>
            checks.Add((value is not null ? await WindowsOps.RegAddString(ctx, PolicyKey, name, value).ConfigureAwait(false) : await WindowsOps.RegDeleteValue(ctx, PolicyKey, name).ConfigureAwait(false), name));

        await RestoreDword("TargetReleaseVersion", snap?.TargetReleaseVersion).ConfigureAwait(false);
        await RestoreString("ProductVersion", snap?.ProductVersion).ConfigureAwait(false);
        await RestoreString("TargetReleaseVersionInfo", snap?.TargetReleaseVersionInfo).ConfigureAwait(false);

        var result = WindowsOps.Summarize(checks, snap is null ? "Version cible retirée : Windows Update reprend son fonctionnement normal." : "Réglages Windows Update d'origine restaurés.");
        if (result.Status == ActionStatus.Reussi && !ctx.Simulation)
        {
            try { File.Delete(snapFile); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        return result;
    }
}
