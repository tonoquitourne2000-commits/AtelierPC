using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Info;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Core.Parsing;

namespace AtelierPC.Core.Actions;

public static class DiagnosticActions
{
	public static IEnumerable<ActionDefinition> Create()
	{
		yield return new ActionDefinition
		{
			Id = "rapport-complet",
			Title = "Rapport complet",
			Description = "Système, disques et fiabilité, périphériques en erreur, pilotes, services, réseau, USB, erreurs des 7 derniers jours et logiciels installés. Enregistré sur la clé.",
			Page = AppPage.Diagnostic,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Générer",
			EstimatedDuration = "1 à 3 min",
			Run = async (ActionContext ctx) =>
			{
				string path = ctx.Paths.ReportFolder(ctx.MachineName, ctx.Now());
				string sub = Path.Combine(path, $"Diagnostic_{ctx.Now():HHmmss}");
				ConfiguredTaskAwaitable<ScriptRunResult> configuredTaskAwaitable = ctx.RunScript("DiagnosticReport.ps1", new string[2] { "-OutDir", sub }, readOnly: true, null, TimeSpan.FromMinutes(15L)).ConfigureAwait(continueOnCapturedContext: false);
				return (await configuredTaskAwaitable).ToActionResult("Rapport") with
				{
					OutputPath = sub
				};
			}
		};
		yield return new ActionDefinition
		{
			Id = "sante-disques",
			Title = "Santé des disques",
			Description = "État, usure, température et erreurs de chaque disque. Aucun CHKDSK ni test de surface.",
			Page = AppPage.Diagnostic,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Analyser",
			Run = async (ActionContext ctx) => (await ctx.RunScript("DiskHealth.ps1", null, readOnly: true).ConfigureAwait(continueOnCapturedContext: false)).ToActionResult("Santé des disques")
		};
		yield return new ActionDefinition
		{
			Id = "test-reseau",
			Title = "Réseau et Internet",
			Description = "Cartes réseau, passerelle détectée automatiquement, Internet, DNS et accès HTTPS.",
			Page = AppPage.Diagnostic,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Tester",
			Run = async (ActionContext ctx) => (await ctx.RunScript("NetworkTest.ps1", null, readOnly: true).ConfigureAwait(continueOnCapturedContext: false)).ToActionResult("Test réseau")
		};
		yield return new ActionDefinition
		{
			Id = "batterie-energie",
			Title = "Batterie et énergie",
			Description = "Rapports Windows de batterie, d'efficacité énergétique (1 minute de mesure) et de mise en veille, enregistrés sur la clé.",
			Page = AppPage.Diagnostic,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Générer",
			EstimatedDuration = "environ 1 min 30",
			Run = BatteryReports
		};
		yield return new ActionDefinition
		{
			Id = "erreurs-recentes",
			Title = "Erreurs système récentes",
			Description = "Erreurs et évènements critiques des 7 derniers jours, regroupés par origine.",
			Page = AppPage.Diagnostic,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Afficher",
			Run = async (ActionContext ctx) => (await ctx.RunScript("RecentErrors.ps1", null, readOnly: true).ConfigureAwait(continueOnCapturedContext: false)).ToActionResult("Erreurs récentes")
		};
		yield return new ActionDefinition
		{
			Id = "bitlocker-etat",
			Title = "État BitLocker",
			Description = "Affiche l'état du chiffrement de chaque lecteur.",
			Page = AppPage.Diagnostic,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Afficher",
			Run = async (ActionContext ctx) => ((await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("manage-bde.exe"), new string[1] { "-status" })
			{
				ReadOnly = true
			}).ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0) ? ActionResult.Ok("État BitLocker affiché dans le journal.") : ActionResult.Warning("BitLocker n'est pas disponible sur cette édition de Windows.")
		};
		yield return new ActionDefinition
		{
			Id = "bitlocker-cles",
			Title = "Clés de récupération BitLocker",
			Description = "Affiche à l'écran les clés de récupération présentes sur ce poste. Elles ne sont jamais enregistrées dans les journaux.",
			Page = AppPage.Diagnostic,
			Risk = RiskLevel.Sensible,
			RunLabel = "Afficher les clés",
			Confirmation = "Les clés de récupération BitLocker vont s'afficher à l'écran. Assurez-vous que personne d'autre ne les voit. Continuer ?",
			Run = ShowBitLockerKeys
		};
	}

	public static async Task<ActionResult> BatteryReports(ActionContext ctx)
	{
		string dir = ctx.Paths.ReportFolder(ctx.MachineName, ctx.Now());
		string stamp = ctx.Now().ToString("HHmmss");
		string powercfg = ctx.Tools.Sys32("powercfg.exe");
		List<ActionResult> results = new List<ActionResult>();
		ctx.Step("Rapport de batterie", 0.0);
		string text = Path.Combine(dir, "Batterie_" + stamp + ".html");
		results.Add(((await ctx.Exec(new ProcessSpec(powercfg, new string[3] { "/batteryreport", "/output", text })
		{
			ReadOnly = true
		}).ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0) ? ActionResult.Ok("Rapport de batterie créé.") : ActionResult.Warning("Rapport de batterie indisponible (poste sans batterie ?)."));
		ctx.Step("Mesure énergétique (60 secondes)", 20.0);
		string energy = Path.Combine(dir, "Energie_" + stamp + ".html");
		ProcessOutcome processOutcome = await ctx.Exec(new ProcessSpec(powercfg, new string[5] { "/energy", "/duration", "60", "/output", energy })
		{
			ReadOnly = true,
			Timeout = TimeSpan.FromMinutes(5L)
		}).ConfigureAwait(continueOnCapturedContext: false);
		ActionResult item;
		if (!File.Exists(energy) && processOutcome.ExitCode != 0)
		{
			item = ActionResult.Warning("Rapport énergétique non créé.");
		}
		else
		{
			item = ((processOutcome.ExitCode == 0) ? ActionResult.Ok("Rapport énergétique créé.") : ActionResult.Warning("Rapport énergétique créé : des anomalies y sont signalées."));
		}
		results.Add(item);
		ctx.Step("Étude de la mise en veille", 90.0);
		string text2 = Path.Combine(dir, "Veille_" + stamp + ".html");
		if ((await ctx.Exec(new ProcessSpec(powercfg, new string[3] { "/sleepstudy", "/output", text2 })
		{
			ReadOnly = true
		}).ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0)
		{
			results.Add(ActionResult.Ok("Étude de veille créée."));
		}
		else
		{
			ctx.Info("Étude de la mise en veille indisponible sur ce poste (veille moderne non prise en charge).");
		}
		ctx.ReportPercent(100.0);
		return ActionResult.Combine(results, "Rapports batterie et énergie créés.") with
		{
			OutputPath = dir
		};
	}

	public static async Task<ActionResult> ShowBitLockerKeys(ActionContext ctx)
	{
		ScriptRunResult scriptRunResult = await ctx.RunScript("BitLockerKeys.ps1", null, readOnly: true, null, null, quiet: true).ConfigureAwait(continueOnCapturedContext: false);
		ScriptMessage.Result result = scriptRunResult.Result;
		if ((object)result != null && result.Status == "FAIL")
		{
			return ActionResult.Failed(result.Text);
		}
		List<RecoveryKeyInfo> list = (from k in scriptRunResult.Json.SelectMany(RecoveryKeyInfo.ListFromJson)
			where !string.IsNullOrWhiteSpace(k.RecoveryPassword)
			select k).ToList();
		foreach (RecoveryKeyInfo item in list)
		{
			Redactor.RegisterSecret(item.RecoveryPassword);
		}
		if (list.Count == 0)
		{
			return ActionResult.Warning("Aucune clé de récupération sur ce poste. Cherchez-la dans le compte Microsoft du client, Entra ID / Active Directory ou une sauvegarde papier.");
		}
		DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(65, 1);
		defaultInterpolatedStringHandler.AppendFormatted(list.Count);
		defaultInterpolatedStringHandler.AppendLiteral(" clé(s) de récupération affichée(s) à l'écran (non journalisées).");
		return ActionResult.Ok(defaultInterpolatedStringHandler.ToStringAndClear()) with
		{
			Data = list
		};
	}
}
