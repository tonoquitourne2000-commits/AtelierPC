using System.Text;
using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;

namespace AtelierPC.Core.Actions;

/// <summary>Préparation de poste : logiciels, mises à jour, Defender, Office.</summary>
public static class PreparationActions
{
    public const string AppInstallerStoreUri = "ms-windows-store://pdp/?ProductId=9NBLGGH4NNS1";

    public static IEnumerable<ActionDefinition> Create()
    {
        yield return PackageActions.Create(remove: false);
        yield return PackageActions.Create(remove: true);
        yield return new ActionDefinition
        {
            Id = ActionIds.StandardPreparation,
            Title = "Préparation standard",
            Description = "Installe les logiciels cochés par défaut, puis lance Windows Update (pilotes inclus), les mises à jour winget et Microsoft Defender.",
            Page = AppPage.Accueil,
            Risk = RiskLevel.ModifieLeSysteme,
            RunLabel = "Lancer la préparation",
            NeedsInternet = true,
            Cancellable = true,
            EstimatedDuration = "20 à 60 min",
            Confirmation = "La préparation standard va installer des logiciels et des mises à jour. Le poste devra peut-être redémarrer à la fin. Continuer ?",
            Run = RunStandardPreparation,
        };

        yield return new ActionDefinition
        {
            Id = ActionIds.InstallSoftware,
            Title = "Installer des logiciels",
            Description = "Installe les logiciels choisis dans le catalogue avec winget, en mode silencieux.",
            Page = AppPage.Preparation,
            Risk = RiskLevel.ModifieLeSysteme,
            RunLabel = "Installer",
            NeedsInternet = true,
            Cancellable = true,
            Input = ActionInputKind.SoftwareSelection,
            Run = ctx => InstallSoftware(ctx, ctx.Inputs.Software ?? ctx.Settings.Software.Where(s => s.Default).ToList()),
        };

        yield return new ActionDefinition
        {
            Id = ActionIds.WindowsUpdate,
            Title = "Windows Update",
            Description = "Recherche, télécharge et installe les mises à jour Windows et les pilotes proposés par Microsoft.",
            Page = AppPage.Preparation,
            Risk = RiskLevel.ModifieLeSysteme,
            NeedsInternet = true,
            EstimatedDuration = "10 à 45 min",
            Run = RunWindowsUpdate,
        };

        yield return new ActionDefinition
        {
            Id = ActionIds.WingetUpgrade,
            Title = "Mettre à jour les logiciels",
            Description = "Met à jour avec winget tous les logiciels installés qui le permettent.",
            Page = AppPage.Preparation,
            Risk = RiskLevel.ModifieLeSysteme,
            NeedsInternet = true,
            EstimatedDuration = "5 à 20 min",
            Run = RunWingetUpgrade,
        };

        yield return new ActionDefinition
        {
            Id = ActionIds.DefenderUpdate,
            Title = "Mettre à jour Microsoft Defender",
            Description = "Télécharge les dernières définitions de virus de Microsoft Defender.",
            Page = AppPage.Preparation,
            Risk = RiskLevel.SansRisque,
            NeedsInternet = true,
            Run = RunDefenderUpdate,
        };

        yield return new ActionDefinition
        {
            Id = ActionIds.Office,
            Title = "Office : installer et activer",
            Description = "Microsoft 365 Personnel par défaut (activation par le compte Microsoft du client, sans clé), ou une autre édition. Installation par l'outil officiel de Microsoft (ODT). Une clé n'est demandée que pour les licences en volume ; elle n'est jamais enregistrée ni journalisée.",
            Page = AppPage.Preparation,
            Risk = RiskLevel.ModifieLeSysteme,
            RunLabel = "Choisir l'édition…",
            NeedsInternet = true,
            EstimatedDuration = "10 à 30 min",
            Input = ActionInputKind.Office,
            Run = RunOffice,
        };

        yield return new ActionDefinition
        {
            Id = ActionIds.InstallWinget,
            Title = "Installer winget",
            Description = "Ouvre la page du Microsoft Store « Programme d'installation d'application », qui fournit winget. À utiliser si winget est absent.",
            Page = AppPage.Preparation,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Ouvrir le Store",
            Run = async ctx =>
            {
                await ctx.OpenInShell(AppInstallerStoreUri).ConfigureAwait(false);
                return ActionResult.Ok("Page du Microsoft Store ouverte : installez ou mettez à jour « Programme d'installation d'application », puis relancez AtelierPC.");
            },
        };
    }

    // --- Logiciels -----------------------------------------------------------

    /// <summary>Langue demandée aux installateurs (winget choisit l'installateur français quand le paquet en propose un).</summary>
    public const string InstallLocale = "fr-FR";

    public static IReadOnlyList<string> WingetInstallArgs(string id, string? locale = InstallLocale)
    {
        var args = new List<string>
        {
            "install", "--id", id, "--exact", "--source", "winget", "--silent",
            "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity",
        };
        if (!string.IsNullOrEmpty(locale)) { args.Add("--locale"); args.Add(locale); }
        return args;
    }

    public static readonly IReadOnlyList<string> WingetUpgradeAllArgs = new[]
    {
        "upgrade", "--all", "--silent", "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity",
    };

    public const string WingetMissingMessage =
        "winget est introuvable sur ce poste. Utilisez « Installer winget » (page Préparation), puis relancez AtelierPC.";

    public static async Task<ActionResult> InstallSoftware(ActionContext ctx, IReadOnlyList<SoftwareItem> items)
    {
        if (items.Count == 0) return ActionResult.Warning("Aucun logiciel sélectionné.");
        var winget = ctx.Tools.FindWinget();
        if (winget is null) return ActionResult.Failed(WingetMissingMessage);

        var results = new List<ActionResult>();
        for (int i = 0; i < items.Count; i++)
        {
            ctx.Token.ThrowIfCancellationRequested();
            var item = items[i];
            // Un identifiant ne doit jamais commencer par « - » (il serait lu comme une option de winget).
            if (!AppSettings.IsValidWingetId(item.WingetId) || !char.IsAsciiLetterOrDigit(item.WingetId[0]))
            {
                results.Add(ActionResult.Failed($"{item.Name} : identifiant winget invalide."));
                continue;
            }
            ctx.Step($"Installation de {item.Name} ({i + 1}/{items.Count})", 100.0 * i / items.Count);
            var o = await ctx.Exec(new ProcessSpec(winget, WingetInstallArgs(item.WingetId)) { Encoding = OutputEncoding.Utf8, Timeout = TimeSpan.FromMinutes(30) }).ConfigureAwait(false);
            if (!o.Simulated && o.ExitCode == ExitCodes.WingetNoApplicableInstaller)
            {
                // Pas d'installateur marqué « français » : l'installateur unique du paquet suit en général la langue de Windows.
                ctx.Info($"{item.Name} : pas d'installateur français distinct, installation standard (langue de Windows).");
                o = await ctx.Exec(new ProcessSpec(winget, WingetInstallArgs(item.WingetId, locale: null)) { Encoding = OutputEncoding.Utf8, Timeout = TimeSpan.FromMinutes(30) }).ConfigureAwait(false);
            }
            ctx.Info($"{item.Name} · WinGet 0x{o.ExitCode:X8}");
            var r = o.Simulated ? ActionResult.Ok($"{item.Name} : simulé.") : ExitCodes.WingetPackage(o.ExitCode, item.Name);
            Report(ctx, r);
            results.Add(r);
        }
        ctx.ReportPercent(100);
        return ActionResult.Combine(results, items.Count == 1 ? $"{items[0].Name} : installé." : $"{items.Count} logiciels installés ou déjà présents.");
    }

    public static async Task<ActionResult> RunWingetUpgrade(ActionContext ctx)
    {
        var winget = ctx.Tools.FindWinget();
        if (winget is null) return ActionResult.Failed(WingetMissingMessage);
        ctx.Step("Mise à jour des logiciels avec winget");
        var o = await ctx.Exec(new ProcessSpec(winget, WingetUpgradeAllArgs) { Encoding = OutputEncoding.Utf8, Timeout = TimeSpan.FromHours(1) }).ConfigureAwait(false);
        return o.Simulated ? ActionResult.Ok("winget : simulé.") : ExitCodes.WingetUpgradeAll(o.ExitCode);
    }

    // --- Mises à jour ----------------------------------------------------------

    public static async Task<ActionResult> RunWindowsUpdate(ActionContext ctx)
    {
        ctx.Step("Windows Update");
        var r = await ctx.RunScript("WindowsUpdate.ps1").ConfigureAwait(false);
        return r.ToActionResult("Windows Update");
    }

    public static async Task<ActionResult> RunDefenderUpdate(ActionContext ctx)
    {
        var cli = ctx.Tools.FindDefenderCli();
        if (cli is null) return ActionResult.Warning("Microsoft Defender est absent ou remplacé par un autre antivirus : rien à mettre à jour.");
        ctx.Step("Mise à jour des définitions Microsoft Defender");
        var o = await ctx.Exec(new ProcessSpec(cli, new[] { "-SignatureUpdate" }) { Timeout = TimeSpan.FromMinutes(20) }).ConfigureAwait(false);
        if (o.Simulated) return ActionResult.Ok("Defender : simulé.");
        return o.ExitCode == 0
            ? ActionResult.Ok("Définitions Microsoft Defender à jour.")
            : ActionResult.Failed($"Mise à jour de Defender impossible (code {ExitCodes.Describe(o.ExitCode)}). Vérifiez la connexion Internet.");
    }

    public static async Task<ActionResult> RunStandardPreparation(ActionContext ctx)
    {
        var software = ctx.Settings.Software.Where(s => s.Default).ToList();
        var results = new List<ActionResult>();

        async Task Phase(string name, Func<Task<ActionResult>> run)
        {
            ctx.Token.ThrowIfCancellationRequested();
            ctx.Step(name);
            var r = await run().ConfigureAwait(false);
            Report(ctx, r);
            results.Add(r);
        }

        if (software.Count > 0) await Phase("Étape 1/4 : logiciels", () => InstallSoftware(ctx, software)).ConfigureAwait(false);
        await Phase("Étape 2/4 : Windows Update", () => RunWindowsUpdate(ctx)).ConfigureAwait(false);
        await Phase("Étape 3/4 : mises à jour winget", () => RunWingetUpgrade(ctx)).ConfigureAwait(false);
        await Phase("Étape 4/4 : Microsoft Defender", () => RunDefenderUpdate(ctx)).ConfigureAwait(false);
        return ActionResult.Combine(results, "Préparation standard terminée sans erreur.");
    }

    // --- Office ------------------------------------------------------------------

    /// <summary>Fichier de configuration ODT. Il ne contient JAMAIS la clé.</summary>
    public static string BuildOdtXml(OfficeSettings office, OfficeProduct product)
    {
        if (!AppSettings.IsSafeToken(product.ProductId) || !AppSettings.IsSafeToken(product.Channel) ||
            !AppSettings.IsSafeToken(office.Language) || office.Architecture is not ("32" or "64"))
            throw new ArgumentException("Configuration Office invalide.");

        var sb = new StringBuilder();
        sb.AppendLine("<Configuration>");
        sb.AppendLine($"  <Add OfficeClientEdition=\"{office.Architecture}\" Channel=\"{product.Channel}\">");
        sb.AppendLine($"    <Product ID=\"{product.ProductId}\">");
        sb.AppendLine($"      <Language ID=\"{office.Language}\" />");
        sb.AppendLine("    </Product>");
        sb.AppendLine("  </Add>");
        sb.AppendLine("  <Display Level=\"Full\" AcceptEULA=\"TRUE\" />");
        sb.AppendLine("</Configuration>");
        return sb.ToString();
    }

    public static async Task<ActionResult> RunOffice(ActionContext ctx)
    {
        var req = ctx.Inputs.Office;
        if (req is null) return ActionResult.Failed("Aucune demande Office reçue.");

        var products = ctx.Settings.Office.Products;
        if (req.ProductIndex < 0 || req.ProductIndex >= products.Count) return ActionResult.Failed("Édition Office inconnue.");
        var product = products[req.ProductIndex];

        // Clé : obligatoire pour les licences en volume, inutile pour Microsoft 365 et les éditions « Retail ».
        string? key = null;
        if (!string.IsNullOrWhiteSpace(req.Key))
        {
            key = OfficeRequest.NormalizeKey(req.Key);
            if (key is null) return ActionResult.Failed("Clé invalide : 25 caractères alphanumériques attendus.");
            Redactor.RegisterSecret(key);
        }
        if (product.KeyNeeded && key is null)
            return ActionResult.Failed($"{product.Label} : une clé de licence est nécessaire pour cette édition.");
        if (req.ActivateOnly && key is null)
            return ActionResult.Failed("« Activer seulement » demande une clé de licence.");

        if (!req.ActivateOnly)
        {
            var setup = ctx.Paths.Resolve(ctx.Settings.Office.SetupPath);
            if (!File.Exists(setup))
                return ActionResult.Failed($"Office Deployment Tool introuvable : copiez setup.exe dans {setup} (Centre de téléchargement Microsoft).");

            string xml = BuildOdtXml(ctx.Settings.Office, product);
            var xmlPath = Path.Combine(Path.GetTempPath(), $"AtelierPC_ODT_{Guid.NewGuid():N}.xml");
            try
            {
                if (!ctx.Simulation) await File.WriteAllTextAsync(xmlPath, xml, new UTF8Encoding(false), ctx.Token).ConfigureAwait(false);
                ctx.Step($"Installation de {product.Label} (téléchargement puis installation)");
                var o = await ctx.Exec(new ProcessSpec(setup, new[] { "/configure", xmlPath }) { Timeout = TimeSpan.FromHours(2) }).ConfigureAwait(false);
                if (!o.Simulated && o.ExitCode != 0)
                    return ActionResult.Failed($"Installation d'Office : échec (code {ExitCodes.Describe(o.ExitCode)}).");
                ctx.Ok("Installation d'Office terminée.");
            }
            finally
            {
                try { if (File.Exists(xmlPath)) File.Delete(xmlPath); } catch { /* fichier temporaire sans secret */ }
            }
        }
        else
        {
            ctx.Info("Office déjà installé : activation seule.");
        }

        if (key is null)
        {
            var how = product.IsSubscription
                ? "ouvrez Word et connectez-vous avec le compte Microsoft qui porte l'abonnement du client."
                : "ouvrez Word et connectez-vous avec le compte Microsoft du client (ou saisissez la clé de la carte d'achat quand Word la demande).";
            return ActionResult.Ok($"{product.Label} installé. Pour l'activer : {how}");
        }

        ctx.Step("Installation de la clé et activation (la clé n'est jamais journalisée)");
        var r = await ctx.RunScript("OfficeActivate.ps1", secretStdin: key, timeout: TimeSpan.FromMinutes(10)).ConfigureAwait(false);
        return r.ToActionResult("Activation d'Office");
    }

    private static void Report(ActionContext ctx, ActionResult r)
    {
        switch (r.Status)
        {
            case ActionStatus.Reussi: ctx.Ok(r.Message); break;
            case ActionStatus.ReussiAvecAvertissements: ctx.Warn(r.Message); break;
            case ActionStatus.Echec: ctx.Error(r.Message); break;
        }
    }
}
