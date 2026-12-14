using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Config;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Info;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Core.Reports;

namespace AtelierPC.Core.Diagnostics;

public static class PcDiagnosticActions
{
	private sealed class OemKeyJson
	{
		public string? Key { get; set; }

		public string? Description { get; set; }
	}

	public const string FullDiagnosticId = "diagnostic-complet";

	public const string OemKeyId = "cle-windows-bios";

	public const string StartupListId = "demarrage-lister";

	public const string StartupSetId = "demarrage-modifier";

	public static IEnumerable<ActionDefinition> Create()
	{
		yield return new ActionDefinition
		{
			Id = "diagnostic-complet",
			Title = "Diagnostic complet et note du PC",
			Description = "Passe en revue Windows, la stabilité, la sécurité, le matériel, les disques (SMART), la batterie et le réseau, calcule la note du PC sur 100 et crée un rapport HTML à remettre au client.",
			Page = AppPage.Diagnostic,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Lancer le diagnostic",
			EstimatedDuration = "1 à 3 min",
			Note = "Lecture seule. Pour une note complète, lancez aussi les tests (page Tests et benchmarks).",
			Run = RunFullDiagnostic
		};
		yield return new ActionDefinition
		{
			Id = "cle-windows-bios",
			Title = "Clé Windows du BIOS",
			Description = "Affiche la clé de produit Windows inscrite par le fabricant dans le BIOS/UEFI (PC vendus avec Windows), utile pour réinstaller ou réactiver.",
			Page = AppPage.Diagnostic,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Afficher",
			Note = "Affichée à l'écran uniquement, jamais écrite dans le journal.",
			Run = RunOemKey
		};
		yield return new ActionDefinition
		{
			Id = "demarrage-lister",
			Title = "Programmes au démarrage",
			Description = "Liste les programmes lancés avec Windows.",
			Page = AppPage.Maintenance,
			Risk = RiskLevel.SansRisque,
			HiddenFromCards = true,
			Run = RunStartupList
		};
		yield return new ActionDefinition
		{
			Id = "demarrage-modifier",
			Title = "Programme au démarrage",
			Description = "Active ou désactive un programme au démarrage, comme le Gestionnaire des tâches (réversible).",
			Page = AppPage.Maintenance,
			Risk = RiskLevel.ModifieLeSysteme,
			HiddenFromCards = true,
			Run = RunStartupSet
		};
	}

	public static async Task<ActionResult> RunFullDiagnostic(ActionContext ctx)
	{
		ctx.Step("Relevé du système", 5.0);
		ScriptRunResult scriptRunResult = await ctx.RunScript("FullDiagnostic.ps1", null, readOnly: true, null, TimeSpan.FromMinutes(10L), quiet: true).ConfigureAwait(continueOnCapturedContext: false);
		object obj;
		if (scriptRunResult.Json.Count <= 0)
		{
			obj = null;
		}
		else
		{
			IReadOnlyList<string> json = scriptRunResult.Json;
			obj = DiagnosticData.FromJson(json[json.Count - 1]);
		}
		DiagnosticData data = (DiagnosticData)obj;
		if (data == null)
		{
			return ActionResult.Failed("Le relevé du système a échoué : " + (scriptRunResult.Errors.LastOrDefault() ?? "aucune donnée reçue."));
		}
		ctx.Step("Santé des disques", 60.0);
		List<DiskHealthEntry> list = new List<DiskHealthEntry>();
		IReadOnlyList<DiskHealthLine> disks;
		if (SmartService.FindSmartctl(ctx.Paths) != null)
		{
			list = await DiskActions.ReadHealth(ctx).ConfigureAwait(continueOnCapturedContext: false);
			DiskHealthSummary diskHealthSummary = DiskActions.ToSummary(list, ctx.Now());
			JsonStore.Save(DiskActions.SummaryFile(ctx.Paths, ctx.MachineName), diskHealthSummary);
			disks = diskHealthSummary.Disks;
		}
		else
		{
			ctx.Warn("smartctl.exe absent de la clé : santé des disques non évaluée.");
			disks = Array.Empty<DiskHealthLine>();
		}
		ctx.Step("Analyse et calcul de la note", 85.0);
		DateTime now = ctx.Now();
		BenchResults bench = new BenchStore(ctx.Paths).Load(ctx.MachineName);
		List<CheckItem> list2 = DiagnosticAnalyzer.Analyze(data, disks, bench, ctx.Inputs.CpuTemperatureC, ctx.Inputs.GpuTemperatureC, now);
		PcScoreResult pcScoreResult = PcScoreCalculator.Compute(data, disks, bench, ctx.Inputs.CpuTemperatureC, now, ctx.MachineName);
		new ScoreStore(ctx.Paths).Save(pcScoreResult);
		foreach (CheckItem item in list2.Where((CheckItem c) =>
		{
			CheckStatus status = c.Status;
			return (uint)(status - 2) <= 1u;
		}))
		{
			string message = item.Title + " : " + item.Detail;
			if (item.Status == CheckStatus.Probleme)
			{
				ctx.Error(message);
			}
			else
			{
				ctx.Warn(message);
			}
		}
		ctx.Ok($"Note du PC : {pcScoreResult.Total}/100 ({pcScoreResult.Grade}).");
		string text = null;
		try
		{
			text = SaveReport(ctx, data, list2, pcScoreResult, list, bench, now);
			ctx.Info("Rapport : " + text);
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			ctx.Warn("Rapport non enregistré : " + ex.Message);
		}
		int num = Enumerable.Count(list2, (CheckItem c) => c.Status == CheckStatus.Probleme);
		int num2 = Enumerable.Count(list2, (CheckItem c) => c.Status == CheckStatus.Attention);
		string message2 = $"Note {pcScoreResult.Total}/100 ({pcScoreResult.Grade}) · {num} problème(s), {num2} point(s) d'attention.";
		ActionResult actionResult = ((num + num2 == 0) ? ActionResult.Ok(message2) : ActionResult.Warning(message2));
		return actionResult with
		{
			Data = new DiagnosticOutcome(data, list2, pcScoreResult, list),
			OutputPath = text
		};
	}

	public static string SaveReport(ActionContext ctx, DiagnosticData d, IReadOnlyList<CheckItem> checks, PcScoreResult score, IReadOnlyList<DiskHealthEntry> disks, BenchResults? bench, DateTime now)
	{
		string subtitle = ctx.MachineName + (string.IsNullOrWhiteSpace(d.Manufacturer) ? "" : (" · " + d.Manufacturer + " " + d.Model)) + " · technicien : " + ctx.Technician;
		HtmlReport htmlReport = new HtmlReport("Diagnostic complet du PC", subtitle, ctx.Settings.Brand.Company);
		htmlReport.Score(score.Total, score.Grade, score.Comment + (score.UsedBenchmarks ? "" : " (performances estimées d'après le matériel : tests non lancés)"));
		htmlReport.Section("Détail de la note");
		htmlReport.Table(new string[3] { "Catégorie", "Points", "Détail" }, from c in score.Categories
			where c.Max > 0.0
			select ((IReadOnlyList<string>, CheckStatus?))(new string[3]
			{
				c.Name,
				$"{c.Points:0.#} / {c.Max:0}",
				string.Join(" · ", c.Details)
			}, (c.Percent < 80) ? ((c.Percent >= 50) ? CheckStatus.Attention : CheckStatus.Probleme) : CheckStatus.Ok));
		if (score.Recommendations.Count > 0)
		{
			htmlReport.Section("Recommandations");
			htmlReport.Checks(score.Recommendations.Select((string r) => new CheckItem("Conseil", r, CheckStatus.Info, string.Empty)));
		}
		foreach (IGrouping<string, CheckItem> item3 in from c in checks
			group c by c.Category)
		{
			htmlReport.Section(item3.Key);
			htmlReport.Checks(item3.OrderByDescending((CheckItem c) => c.Status));
		}
		htmlReport.Section("Fiche du poste");
		(string, string) tuple = ("Nom", ctx.MachineName);
		(string, string) tuple2 = ("Fabricant / modèle", (d.Manufacturer + " " + d.Model).Trim());
		(string, string) tuple3 = ("Windows", $"{d.OsCaption} {d.OsDisplayVersion} (build {d.OsBuild})");
		(string, string) tuple4 = ("Installé le", d.InstallDate);
		(string, string) tuple5 = ("Processeur", d.CpuName);
		double? ramGb = d.RamGb;
		object item;
		if (ramGb.HasValue)
		{
			double valueOrDefault = ramGb.GetValueOrDefault();
			item = $"{valueOrDefault:0.#} Go";
		}
		else
		{
			item = null;
		}
		(string, string) tuple6 = ("Mémoire", (string)item);
		(string, string) tuple7 = ("Carte(s) graphique(s)", string.Join(" · ", d.Gpus.Select((GpuInfo g) => g.Name)));
		bool? uefi = d.Uefi;
		string item2;
		if (uefi.HasValue)
		{
			item2 = ((uefi != true) ? "BIOS hérité" : "UEFI");
		}
		else
		{
			item2 = null;
		}
		htmlReport.KeyValues(new (string, string)[9]
		{
			tuple,
			tuple2,
			tuple3,
			tuple4,
			tuple5,
			tuple6,
			tuple7,
			("Mode de démarrage", item2),
			("Plan d'alimentation", d.PowerPlan)
		});
		if (disks.Count > 0)
		{
			DiskActions.AppendSmart(htmlReport, disks);
		}
		string path = Path.Combine(ctx.Paths.ReportFolder(ctx.MachineName, now), $"Diagnostic_complet_{now:HHmm}.html");
		return htmlReport.Save(path, now);
	}

	public static async Task<ActionResult> RunOemKey(ActionContext ctx)
	{
		ScriptRunResult scriptRunResult = await ctx.RunScript("OemKey.ps1", null, readOnly: true, null, null, quiet: true).ConfigureAwait(continueOnCapturedContext: false);
		OemKeyJson oemKeyJson = null;
		if (scriptRunResult.Json.Count > 0)
		{
			try
			{
				IReadOnlyList<string> json = scriptRunResult.Json;
				oemKeyJson = JsonSerializer.Deserialize<OemKeyJson>(json[json.Count - 1], JsonStore.Options);
			}
			catch (JsonException)
			{
			}
		}
		string text = oemKeyJson?.Key;
		if (text != null && text.Length > 0)
		{
			Redactor.RegisterSecret(text);
			RecoveryKeyInfo item = new RecoveryKeyInfo
			{
				MountPoint = "Clé Windows du fabricant",
				KeyProtectorId = (string.IsNullOrWhiteSpace(oemKeyJson.Description) ? "Clé OEM (BIOS/UEFI)" : oemKeyJson.Description),
				RecoveryPassword = text
			};
			return ActionResult.Ok("Clé du fabricant affichée à l'écran (non journalisée).") with
			{
				Data = new List<RecoveryKeyInfo> { item }
			};
		}
		return scriptRunResult.ToActionResult("Clé Windows du BIOS");
	}

	public static async Task<ActionResult> RunStartupList(ActionContext ctx)
	{
		ScriptRunResult scriptRunResult = await ctx.RunScript("Startup.ps1", new string[2] { "-Mode", "list" }, readOnly: true, null, null, quiet: true).ConfigureAwait(continueOnCapturedContext: false);
		if (scriptRunResult.Json.Count == 0)
		{
			string text;
			if (scriptRunResult.Errors.Count <= 0)
			{
				text = ".";
			}
			else
			{
				IReadOnlyList<string> errors = scriptRunResult.Errors;
				text = " : " + errors[errors.Count - 1];
			}
			return ActionResult.Failed("Lecture des programmes au démarrage impossible" + text);
		}
		IReadOnlyList<string> json = scriptRunResult.Json;
		List<StartupItem> list = StartupItem.ListFromJson(json[json.Count - 1]);
		DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(43, 2);
		defaultInterpolatedStringHandler.AppendFormatted(list.Count);
		defaultInterpolatedStringHandler.AppendLiteral(" programme(s) au démarrage, dont ");
		defaultInterpolatedStringHandler.AppendFormatted(Enumerable.Count(list, (StartupItem i) => i.Enabled));
		defaultInterpolatedStringHandler.AppendLiteral(" actif(s).");
		return ActionResult.Ok(defaultInterpolatedStringHandler.ToStringAndClear()) with
		{
			Data = list
		};
	}

	public static async Task<ActionResult> RunStartupSet(ActionContext ctx)
	{
		StartupItem startupItem = ctx.Inputs.StartupItem;
		if (startupItem == null || !StartupItem.KnownLocations.Contains(startupItem.Location) || string.IsNullOrWhiteSpace(startupItem.Name))
		{
			return ActionResult.Failed("Aucun programme sélectionné.");
		}
		ctx.Step((startupItem.Enabled ? "Activation" : "Désactivation") + " de « " + startupItem.Name + " » au démarrage");
		return (await ctx.RunScript("Startup.ps1", new string[8]
		{
			"-Mode",
			"set",
			"-Location",
			startupItem.Location,
			"-Name",
			startupItem.Name,
			"-Enable",
			startupItem.Enabled ? "1" : "0"
		}).ConfigureAwait(continueOnCapturedContext: false)).ToActionResult("Programme au démarrage");
	}
}
