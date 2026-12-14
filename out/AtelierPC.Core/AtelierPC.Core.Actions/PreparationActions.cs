using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;

namespace AtelierPC.Core.Actions;

public static class PreparationActions
{
	public const string AppInstallerStoreUri = "ms-windows-store://pdp/?ProductId=9NBLGGH4NNS1";

	public const string InstallLocale = "fr-FR";

	public static readonly IReadOnlyList<string> WingetUpgradeAllArgs = new string[6] { "upgrade", "--all", "--silent", "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity" };

	public const string WingetMissingMessage = "winget est introuvable sur ce poste. Utilisez « Installer winget » (page Préparation), puis relancez AtelierPC.";

	public static IEnumerable<ActionDefinition> Create()
	{
		yield return PackageActions.Create(remove: false);
		yield return PackageActions.Create(remove: true);
		yield return new ActionDefinition
		{
			Id = "preparation-standard",
			Title = "Préparation standard",
			Description = "Installe les logiciels cochés par défaut, puis lance Windows Update (pilotes inclus), les mises à jour winget et Microsoft Defender.",
			Page = AppPage.Accueil,
			Risk = RiskLevel.ModifieLeSysteme,
			RunLabel = "Lancer la préparation",
			NeedsInternet = true,
			Cancellable = true,
			EstimatedDuration = "20 à 60 min",
			Confirmation = "La préparation standard va installer des logiciels et des mises à jour. Le poste devra peut-être redémarrer à la fin. Continuer ?",
			Run = RunStandardPreparation
		};
		yield return new ActionDefinition
		{
			Id = "logiciels-installer",
			Title = "Installer des logiciels",
			Description = "Installe les logiciels choisis dans le catalogue avec winget, en mode silencieux.",
			Page = AppPage.Preparation,
			Risk = RiskLevel.ModifieLeSysteme,
			RunLabel = "Installer",
			NeedsInternet = true,
			Cancellable = true,
			Input = ActionInputKind.SoftwareSelection,
			Run = (ActionContext ctx) => InstallSoftware(ctx, ctx.Inputs.Software ?? ctx.Settings.Software.Where((SoftwareItem s) => s.Default).ToList())
		};
		yield return new ActionDefinition
		{
			Id = "windows-update",
			Title = "Windows Update",
			Description = "Recherche, télécharge et installe les mises à jour Windows et les pilotes proposés par Microsoft.",
			Page = AppPage.Preparation,
			Risk = RiskLevel.ModifieLeSysteme,
			NeedsInternet = true,
			EstimatedDuration = "10 à 45 min",
			Run = RunWindowsUpdate
		};
		yield return new ActionDefinition
		{
			Id = "winget-mettre-a-jour",
			Title = "Mettre à jour les logiciels",
			Description = "Met à jour avec winget tous les logiciels installés qui le permettent.",
			Page = AppPage.Preparation,
			Risk = RiskLevel.ModifieLeSysteme,
			NeedsInternet = true,
			EstimatedDuration = "5 à 20 min",
			Run = RunWingetUpgrade
		};
		yield return new ActionDefinition
		{
			Id = "defender-mettre-a-jour",
			Title = "Mettre à jour Microsoft Defender",
			Description = "Télécharge les dernières définitions de virus de Microsoft Defender.",
			Page = AppPage.Preparation,
			Risk = RiskLevel.SansRisque,
			NeedsInternet = true,
			Run = RunDefenderUpdate
		};
		yield return new ActionDefinition
		{
			Id = "office",
			Title = "Office : installer et activer",
			Description = "Microsoft 365 Personnel par défaut (activation par le compte Microsoft du client, sans clé), ou une autre édition. Installation par l'outil officiel de Microsoft (ODT). Une clé n'est demandée que pour les licences en volume ; elle n'est jamais enregistrée ni journalisée.",
			Page = AppPage.Preparation,
			Risk = RiskLevel.ModifieLeSysteme,
			RunLabel = "Choisir l'édition…",
			NeedsInternet = true,
			EstimatedDuration = "10 à 30 min",
			Input = ActionInputKind.Office,
			Run = RunOffice
		};
		yield return new ActionDefinition
		{
			Id = "winget-installer",
			Title = "Installer winget",
			Description = "Ouvre la page du Microsoft Store « Programme d'installation d'application », qui fournit winget. À utiliser si winget est absent.",
			Page = AppPage.Preparation,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Ouvrir le Store",
			Run = async (ActionContext ctx) =>
			{
				await ctx.OpenInShell("ms-windows-store://pdp/?ProductId=9NBLGGH4NNS1").ConfigureAwait(continueOnCapturedContext: false);
				return ActionResult.Ok("Page du Microsoft Store ouverte : installez ou mettez à jour « Programme d'installation d'application », puis relancez AtelierPC.");
			}
		};
	}

	public static IReadOnlyList<string> WingetInstallArgs(string id, string? locale = "fr-FR")
	{
		List<string> list = new List<string> { "install", "--id", id, "--exact", "--source", "winget", "--silent", "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity" };
		if (!string.IsNullOrEmpty(locale))
		{
			list.Add("--locale");
			list.Add(locale);
		}
		return list;
	}

	public static async Task<ActionResult> InstallSoftware(ActionContext ctx, IReadOnlyList<SoftwareItem> items)
	{
		if (items.Count == 0)
		{
			return ActionResult.Warning("Aucun logiciel sélectionné.");
		}
		string winget = ctx.Tools.FindWinget();
		if (winget == null)
		{
			return ActionResult.Failed("winget est introuvable sur ce poste. Utilisez « Installer winget » (page Préparation), puis relancez AtelierPC.");
		}
		List<ActionResult> results = new List<ActionResult>();
		for (int i = 0; i < items.Count; i++)
		{
			ctx.Token.ThrowIfCancellationRequested();
			SoftwareItem item = items[i];
			if (!AppSettings.IsValidWingetId(item.WingetId) || !char.IsAsciiLetterOrDigit(item.WingetId[0]))
			{
				results.Add(ActionResult.Failed(item.Name + " : identifiant winget invalide."));
				continue;
			}
			ctx.Step($"Installation de {item.Name} ({i + 1}/{items.Count})", 100.0 * (double)i / (double)items.Count);
			ProcessOutcome processOutcome = await ctx.Exec(new ProcessSpec(winget, WingetInstallArgs(item.WingetId))
			{
				Encoding = OutputEncoding.Utf8,
				Timeout = TimeSpan.FromMinutes(30L)
			}).ConfigureAwait(continueOnCapturedContext: false);
			if (!processOutcome.Simulated && processOutcome.ExitCode == -1978335216)
			{
				ctx.Info(item.Name + " : pas d'installateur français distinct, installation standard (langue de Windows).");
				processOutcome = await ctx.Exec(new ProcessSpec(winget, WingetInstallArgs(item.WingetId, null))
				{
					Encoding = OutputEncoding.Utf8,
					Timeout = TimeSpan.FromMinutes(30L)
				}).ConfigureAwait(continueOnCapturedContext: false);
			}
			ctx.Info($"{item.Name} · WinGet 0x{processOutcome.ExitCode:X8}");
			ActionResult actionResult = (processOutcome.Simulated ? ActionResult.Ok(item.Name + " : simulé.") : ExitCodes.WingetPackage(processOutcome.ExitCode, item.Name));
			Report(ctx, actionResult);
			results.Add(actionResult);
		}
		ctx.ReportPercent(100.0);
		return ActionResult.Combine(results, (items.Count == 1) ? (items[0].Name + " : installé.") : $"{items.Count} logiciels installés ou déjà présents.");
	}

	public static async Task<ActionResult> RunWingetUpgrade(ActionContext ctx)
	{
		string text = ctx.Tools.FindWinget();
		if (text == null)
		{
			return ActionResult.Failed("winget est introuvable sur ce poste. Utilisez « Installer winget » (page Préparation), puis relancez AtelierPC.");
		}
		ctx.Step("Mise à jour des logiciels avec winget");
		ProcessOutcome processOutcome = await ctx.Exec(new ProcessSpec(text, WingetUpgradeAllArgs)
		{
			Encoding = OutputEncoding.Utf8,
			Timeout = TimeSpan.FromHours(1)
		}).ConfigureAwait(continueOnCapturedContext: false);
		return processOutcome.Simulated ? ActionResult.Ok("winget : simulé.") : ExitCodes.WingetUpgradeAll(processOutcome.ExitCode);
	}

	public static async Task<ActionResult> RunWindowsUpdate(ActionContext ctx)
	{
		ctx.Step("Windows Update");
		return (await ctx.RunScript("WindowsUpdate.ps1").ConfigureAwait(continueOnCapturedContext: false)).ToActionResult("Windows Update");
	}

	public static async Task<ActionResult> RunDefenderUpdate(ActionContext ctx)
	{
		string text = ctx.Tools.FindDefenderCli();
		if (text == null)
		{
			return ActionResult.Warning("Microsoft Defender est absent ou remplacé par un autre antivirus : rien à mettre à jour.");
		}
		ctx.Step("Mise à jour des définitions Microsoft Defender");
		ProcessOutcome processOutcome = await ctx.Exec(new ProcessSpec(text, new string[1] { "-SignatureUpdate" })
		{
			Timeout = TimeSpan.FromMinutes(20L)
		}).ConfigureAwait(continueOnCapturedContext: false);
		if (processOutcome.Simulated)
		{
			return ActionResult.Ok("Defender : simulé.");
		}
		return (processOutcome.ExitCode == 0) ? ActionResult.Ok("Définitions Microsoft Defender à jour.") : ActionResult.Failed("Mise à jour de Defender impossible (code " + ExitCodes.Describe(processOutcome.ExitCode) + "). Vérifiez la connexion Internet.");
	}

	public static async Task<ActionResult> RunStandardPreparation(ActionContext ctx)
	{
		List<SoftwareItem> software = ctx.Settings.Software.Where((SoftwareItem s) => s.Default).ToList();
		List<ActionResult> results = new List<ActionResult>();
		if (software.Count > 0)
		{
			await Phase("Étape 1/4 : logiciels", () => InstallSoftware(ctx, software)).ConfigureAwait(continueOnCapturedContext: false);
		}
		await Phase("Étape 2/4 : Windows Update", () => RunWindowsUpdate(ctx)).ConfigureAwait(continueOnCapturedContext: false);
		await Phase("Étape 3/4 : mises à jour winget", () => RunWingetUpgrade(ctx)).ConfigureAwait(continueOnCapturedContext: false);
		await Phase("Étape 4/4 : Microsoft Defender", () => RunDefenderUpdate(ctx)).ConfigureAwait(continueOnCapturedContext: false);
		return ActionResult.Combine(results, "Préparation standard terminée sans erreur.");
		async Task Phase(string name, Func<Task<ActionResult>> run)
		{
			ctx.Token.ThrowIfCancellationRequested();
			ctx.Step(name);
			ActionResult actionResult = await run().ConfigureAwait(continueOnCapturedContext: false);
			Report(ctx, actionResult);
			results.Add(actionResult);
		}
	}

	public static string BuildOdtXml(OfficeSettings office, OfficeProduct product)
	{
		bool flag = !AppSettings.IsSafeToken(product.ProductId) || !AppSettings.IsSafeToken(product.Channel) || !AppSettings.IsSafeToken(office.Language);
		if (!flag)
		{
			string architecture = office.Architecture;
			bool flag2 = ((architecture == "32" || architecture == "64") ? true : false);
			flag = !flag2;
		}
		if (flag)
		{
			throw new ArgumentException("Configuration Office invalide.");
		}
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("<Configuration>");
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(41, 2, stringBuilder2);
		handler.AppendLiteral("  <Add OfficeClientEdition=\"");
		handler.AppendFormatted(office.Architecture);
		handler.AppendLiteral("\" Channel=\"");
		handler.AppendFormatted(product.Channel);
		handler.AppendLiteral("\">");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(19, 1, stringBuilder2);
		handler.AppendLiteral("    <Product ID=\"");
		handler.AppendFormatted(product.ProductId);
		handler.AppendLiteral("\">");
		stringBuilder4.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(24, 1, stringBuilder2);
		handler.AppendLiteral("      <Language ID=\"");
		handler.AppendFormatted(office.Language);
		handler.AppendLiteral("\" />");
		stringBuilder5.AppendLine(ref handler);
		stringBuilder.AppendLine("    </Product>");
		stringBuilder.AppendLine("  </Add>");
		stringBuilder.AppendLine("  <Display Level=\"Full\" AcceptEULA=\"TRUE\" />");
		stringBuilder.AppendLine("</Configuration>");
		return stringBuilder.ToString();
	}

	public static async Task<ActionResult> RunOffice(ActionContext ctx)
	{
		OfficeRequest office = ctx.Inputs.Office;
		if (office == null)
		{
			return ActionResult.Failed("Aucune demande Office reçue.");
		}
		List<OfficeProduct> products = ctx.Settings.Office.Products;
		if (office.ProductIndex < 0 || office.ProductIndex >= products.Count)
		{
			return ActionResult.Failed("Édition Office inconnue.");
		}
		OfficeProduct product = products[office.ProductIndex];
		string key = null;
		if (!string.IsNullOrWhiteSpace(office.Key))
		{
			key = OfficeRequest.NormalizeKey(office.Key);
			if (key == null)
			{
				return ActionResult.Failed("Clé invalide : 25 caractères alphanumériques attendus.");
			}
			Redactor.RegisterSecret(key);
		}
		if (product.KeyNeeded && key == null)
		{
			return ActionResult.Failed(product.Label + " : une clé de licence est nécessaire pour cette édition.");
		}
		if (office.ActivateOnly && key == null)
		{
			return ActionResult.Failed("« Activer seulement » demande une clé de licence.");
		}
		if (!office.ActivateOnly)
		{
			string setup = ctx.Paths.Resolve(ctx.Settings.Office.SetupPath);
			if (!File.Exists(setup))
			{
				return ActionResult.Failed("Office Deployment Tool introuvable : copiez setup.exe dans " + setup + " (Centre de téléchargement Microsoft).");
			}
			string contents = BuildOdtXml(ctx.Settings.Office, product);
			string xmlPath = Path.Combine(Path.GetTempPath(), $"AtelierPC_ODT_{Guid.NewGuid():N}.xml");
			try
			{
				if (!ctx.Simulation)
				{
					await File.WriteAllTextAsync(xmlPath, contents, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), ctx.Token).ConfigureAwait(continueOnCapturedContext: false);
				}
				ctx.Step("Installation de " + product.Label + " (téléchargement puis installation)");
				ProcessOutcome processOutcome = await ctx.Exec(new ProcessSpec(setup, new string[2] { "/configure", xmlPath })
				{
					Timeout = TimeSpan.FromHours(2)
				}).ConfigureAwait(continueOnCapturedContext: false);
				if (!processOutcome.Simulated && processOutcome.ExitCode != 0)
				{
					return ActionResult.Failed("Installation d'Office : échec (code " + ExitCodes.Describe(processOutcome.ExitCode) + ").");
				}
				ctx.Ok("Installation d'Office terminée.");
			}
			finally
			{
				try
				{
					if (File.Exists(xmlPath))
					{
						File.Delete(xmlPath);
					}
				}
				catch
				{
				}
			}
		}
		else
		{
			ctx.Info("Office déjà installé : activation seule.");
		}
		if (key == null)
		{
			string text = (product.IsSubscription ? "ouvrez Word et connectez-vous avec le compte Microsoft qui porte l'abonnement du client." : "ouvrez Word et connectez-vous avec le compte Microsoft du client (ou saisissez la clé de la carte d'achat quand Word la demande).");
			return ActionResult.Ok(product.Label + " installé. Pour l'activer : " + text);
		}
		ctx.Step("Installation de la clé et activation (la clé n'est jamais journalisée)");
		return (await ctx.RunScript("OfficeActivate.ps1", null, readOnly: false, key, TimeSpan.FromMinutes(10L)).ConfigureAwait(continueOnCapturedContext: false)).ToActionResult("Activation d'Office");
	}

	private static void Report(ActionContext ctx, ActionResult r)
	{
		switch (r.Status)
		{
		case ActionStatus.Reussi:
			ctx.Ok(r.Message);
			break;
		case ActionStatus.ReussiAvecAvertissements:
			ctx.Warn(r.Message);
			break;
		case ActionStatus.Echec:
			ctx.Error(r.Message);
			break;
		}
	}
}
