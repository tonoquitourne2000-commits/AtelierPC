using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Text.RegularExpressions.Generated;
using System.Threading.Tasks;
using AtelierPC.Core.Config;
using AtelierPC.Core.Diagnostics;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Core.Reports;

namespace AtelierPC.Core.Actions;

public static class UpgradeActions
{
	public const string CheckId = "windows-compatibilite";

	public const string UpgradeId = "windows-mettre-a-niveau";

	public const string AssistantId = "windows-assistant";

	public const string PolicyKey = "HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate";

	public const string DownloadPage = "https://www.microsoft.com/fr-fr/software-download/windows11";

	public const double MinFreeGb = 20.0;

	public static IEnumerable<ActionDefinition> Create()
	{
		yield return new ActionDefinition
		{
			Id = "windows-compatibilite",
			Title = "Compatibilité et version de Windows",
			Description = "Vérifie la version installée et les exigences de Windows 11 (TPM 2.0, démarrage sécurisé, UEFI, mémoire, disque, processeur selon l'évaluation de Windows) et indique le chemin de mise à niveau.",
			Page = AppPage.Preparation,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Vérifier",
			Run = RunCheck
		};
		yield return new ActionDefinition
		{
			Id = "windows-mettre-a-niveau",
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
			ReadState = ReadTarget
		};
		yield return new ActionDefinition
		{
			Id = "windows-assistant",
			Title = "Outils de mise à niveau Microsoft",
			Description = "Ouvre la page officielle de téléchargement de Windows 11 (Assistant d'installation, outil de création de média, image ISO) et la page Windows Update.",
			Page = AppPage.Preparation,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Ouvrir",
			NeedsInternet = true,
			Run = async (ActionContext ctx) =>
			{
				await ctx.OpenInShell("ms-settings:windowsupdate").ConfigureAwait(continueOnCapturedContext: false);
				await ctx.OpenInShell("https://www.microsoft.com/fr-fr/software-download/windows11").ConfigureAwait(continueOnCapturedContext: false);
				return ActionResult.Ok("Pages Windows Update et téléchargement de Windows 11 ouvertes.");
			}
		};
	}

	[GeneratedRegex("^(\\d{2})H([12])$", RegexOptions.IgnoreCase)]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.13.2411")]
	private static Regex VersionPattern()
	{
		return _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__VersionPattern_0.Instance;
	}

	public static int? VersionRank(string? v)
	{
		if (v == null)
		{
			return null;
		}
		Match match = VersionPattern().Match(v.Trim());
		if (!match.Success)
		{
			return null;
		}
		return int.Parse(match.Groups[1].Value) * 10 + int.Parse(match.Groups[2].Value);
	}

	public static string DescribePath(Win11Info i, string target)
	{
		if (i.IsWindows11 != true)
		{
			return "Windows 10 → Windows 11 " + target + " : mise à niveau complète (environ 4 Go, 1 à 2 h). Les fichiers et applications sont conservés.";
		}
		int? num = VersionRank(i.DisplayVersion);
		int? num2 = VersionRank(target);
		if (num.HasValue && num2.HasValue && num >= num2)
		{
			return $"Windows 11 {i.DisplayVersion} : déjà à la version {target} ou plus récente.";
		}
		int? build = i.Build;
		if (build.HasValue && build.GetValueOrDefault() >= 26100)
		{
			return $"Windows 11 {i.DisplayVersion} → {target} : petit package d'activation (quelques minutes, un redémarrage).";
		}
		return $"Windows 11 {i.DisplayVersion} → {target} : mise à jour de fonctionnalités complète (environ 4 Go, 1 h environ).";
	}

	public static bool IsUpToDate(Win11Info i, string target)
	{
		if (i.IsWindows11 == true)
		{
			int? num = VersionRank(i.DisplayVersion);
			if (num.HasValue)
			{
				int valueOrDefault = num.GetValueOrDefault();
				num = VersionRank(target);
				if (num.HasValue)
				{
					int valueOrDefault2 = num.GetValueOrDefault();
					return valueOrDefault >= valueOrDefault2;
				}
			}
		}
		return false;
	}

	public static string ExplainRedReason(string reason)
	{
		IEnumerable<string> source = (from p in reason.Split(new char[3] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
			select p.Trim()).Distinct();
		return string.Join(", ", source.Select((string p) =>
		{
			switch (p.ToLowerInvariant())
			{
			case "cpufms":
			case "cpumodel":
			case "cpu":
				return "processeur non pris en charge";
			case "tpm":
				return "puce TPM 2.0 absente ou désactivée";
			case "uefisecureboot":
			case "secureboot":
				return "démarrage sécurisé indisponible";
			case "memory":
			case "ram":
				return "mémoire insuffisante";
			case "disksize":
			case "systemdrivesize":
				return "disque système trop petit";
			case "cpucores":
				return "pas assez de cœurs";
			case "cpufrequency":
				return "processeur trop lent";
			case "popcnt":
			case "sse42":
				return "instructions processeur manquantes (SSE4.2/POPCNT)";
			default:
				return p;
			}
		}));
	}

	public static UpgradeCheck Evaluate(Win11Info i, string target)
	{
		List<CheckItem> checks = new List<CheckItem>();
		DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(10, 4);
		defaultInterpolatedStringHandler.AppendFormatted(i.OsCaption);
		defaultInterpolatedStringHandler.AppendLiteral(" ");
		defaultInterpolatedStringHandler.AppendFormatted(i.DisplayVersion);
		defaultInterpolatedStringHandler.AppendLiteral(" (build ");
		defaultInterpolatedStringHandler.AppendFormatted(i.Build);
		int? ubr = i.Ubr;
		defaultInterpolatedStringHandler.AppendFormatted((ubr.HasValue && ubr.GetValueOrDefault() > 0) ? ("." + i.Ubr) : "");
		defaultInterpolatedStringHandler.AppendLiteral(")");
		Add("Version installée", CheckStatus.Info, defaultInterpolatedStringHandler.ToStringAndClear());
		int s;
		if (i.Cpu64 != false)
		{
			ubr = i.CpuCores;
			if (!ubr.HasValue || ubr.GetValueOrDefault() >= 2)
			{
				ubr = i.CpuMhz;
				if (ubr.HasValue)
				{
					int valueOrDefault = ubr.GetValueOrDefault();
					if (valueOrDefault > 0 && valueOrDefault < 1000)
					{
						goto IL_0129;
					}
				}
				s = 0;
				goto IL_012a;
			}
		}
		goto IL_0129;
		IL_0129:
		s = 3;
		goto IL_012a;
		IL_012a:
		Add("Processeur 64 bits, 2 cœurs, 1 GHz", (CheckStatus)s, $"{i.CpuName} · {i.CpuCores} cœurs · {(double)i.CpuMhz.GetValueOrDefault() / 1000.0:0.0#} GHz");
		double? ramGb = i.RamGb;
		Add("Mémoire (4 Go)", (ramGb.HasValue && ramGb.GetValueOrDefault() < 3.5) ? CheckStatus.Probleme : CheckStatus.Ok, $"{i.RamGb:0.#} Go");
		ramGb = i.SystemDriveGb;
		Add("Disque système (64 Go)", (ramGb.HasValue && ramGb.GetValueOrDefault() < 60.0) ? CheckStatus.Probleme : CheckStatus.Ok, $"{i.SystemDriveGb:0} Go");
		ramGb = i.SystemFreeGb;
		int s2 = ((ramGb.HasValue && ramGb.GetValueOrDefault() < 20.0) ? 2 : 0);
		string d = $"{i.SystemFreeGb:0} Go libres";
		ramGb = i.SystemFreeGb;
		Add("Espace libre (20 Go pour la mise à niveau)", (CheckStatus)s2, d, (ramGb.HasValue && ramGb.GetValueOrDefault() < 20.0) ? "Libérer de l'espace avant la mise à niveau." : null);
		Add("Démarrage UEFI", (i.Uefi != true) ? CheckStatus.Probleme : CheckStatus.Ok, (i.Uefi == true) ? "UEFI" : "BIOS hérité", (i.Uefi == true) ? null : "Convertir le disque en GPT (mbr2gpt) puis passer l'UEFI en mode UEFI : intervention avancée.");
		int s3 = ((i.SecureBootCapable != true) ? 3 : 0);
		string d2;
		if (i.SecureBootEnabled == true)
		{
			d2 = "Actif";
		}
		else
		{
			d2 = ((i.SecureBootCapable == true) ? "Pris en charge (désactivé)" : "Non pris en charge");
		}
		Add("Démarrage sécurisé", (CheckStatus)s3, d2);
		bool flag = i.TpmPresent == true && (i.TpmVersion ?? "").StartsWith('2');
		Add("Puce TPM 2.0", (!flag) ? CheckStatus.Probleme : CheckStatus.Ok, (i.TpmPresent == true) ? ("TPM " + i.TpmVersion) : "Aucune puce TPM détectée", flag ? null : "Activer le TPM (Intel PTT / AMD fTPM) dans l'UEFI si le processeur le permet.");
		List<AppraiserResult> list = i.Appraiser.Where((AppraiserResult a) => string.Equals(a.UpgEx, "Red", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(a.RedReason) && !string.Equals(a.RedReason, "None", StringComparison.OrdinalIgnoreCase)).ToList();
		if (i.Appraiser.Count == 0)
		{
			Add("Évaluation de Windows", CheckStatus.Info, "Windows n'a pas encore évalué ce PC (le processeur n'est pas vérifié par AtelierPC).", "Liste officielle des processeurs : Intel 8e génération et plus, AMD Ryzen 2000 et plus (sauf exceptions).");
		}
		else if (list.Count > 0)
		{
			Add("Évaluation de Windows", CheckStatus.Probleme, "Windows juge ce PC incompatible : " + string.Join(" ; ", list.Select((AppraiserResult r) => ExplainRedReason(r.RedReason)).Distinct()));
		}
		else
		{
			Add("Évaluation de Windows", CheckStatus.Ok, "Windows ne signale aucun blocage.");
		}
		bool compatible = i.IsWindows11 == true || checks.All((CheckItem c) => c.Status != CheckStatus.Probleme);
		return new UpgradeCheck(i, checks, compatible, DescribePath(i, target));
		void Add(string t, CheckStatus status, string detail, string? a = null)
		{
			checks.Add(new CheckItem("Windows 11", t, status, detail, a));
		}
	}

	public static async Task<Win11Info?> ReadInfo(ActionContext ctx)
	{
		ScriptRunResult scriptRunResult = await ctx.RunScript("Win11Check.ps1", null, readOnly: true, null, null, quiet: true).ConfigureAwait(continueOnCapturedContext: false);
		object result;
		if (scriptRunResult.Json.Count <= 0)
		{
			result = null;
		}
		else
		{
			IReadOnlyList<string> json = scriptRunResult.Json;
			result = Win11Info.FromJson(json[json.Count - 1]);
		}
		return (Win11Info?)result;
	}

	public static async Task<ActionResult> RunCheck(ActionContext ctx)
	{
		ctx.Step("Vérification de la compatibilité");
		Win11Info win11Info = await ReadInfo(ctx).ConfigureAwait(continueOnCapturedContext: false);
		if (win11Info == null)
		{
			return ActionResult.Failed("Lecture des informations Windows impossible.");
		}
		string targetVersion = ctx.Settings.Windows.TargetVersion;
		UpgradeCheck upgradeCheck = Evaluate(win11Info, targetVersion);
		foreach (CheckItem check in upgradeCheck.Checks)
		{
			string message = check.Title + " : " + check.Detail;
			switch (check.Status)
			{
			case CheckStatus.Probleme:
				ctx.Error(message);
				break;
			case CheckStatus.Attention:
				ctx.Warn(message);
				break;
			default:
				ctx.Info(message);
				break;
			}
		}
		ctx.Info(upgradeCheck.Path);
		string message2;
		if (win11Info.IsWindows11 == true)
		{
			message2 = upgradeCheck.Path;
		}
		else
		{
			message2 = (upgradeCheck.Compatible ? ("Compatible Windows 11. " + upgradeCheck.Path) : "PC non compatible Windows 11 (voir le détail dans le journal). AtelierPC ne contourne pas ces exigences.");
		}
		ActionResult actionResult = ((upgradeCheck.Compatible && upgradeCheck.Checks.All((CheckItem c) => c.Status != CheckStatus.Attention)) ? ActionResult.Ok(message2) : ActionResult.Warning(message2));
		return actionResult with
		{
			Data = upgradeCheck
		};
	}

	private static string SnapshotFile(ActionContext ctx)
	{
		return Path.Combine(ctx.Paths.StateDir, FileLogSink.SafeName(ctx.MachineName) + "_windows_cible.json");
	}

	public static async Task<string?> ReadTarget(ActionContext ctx)
	{
		if (await WindowsOps.RegQueryDword(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate", "TargetReleaseVersion").ConfigureAwait(continueOnCapturedContext: false) != 1)
		{
			return "Aucune cible";
		}
		return string.Concat(str3: await WindowsOps.RegQueryString(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate", "TargetReleaseVersionInfo").ConfigureAwait(continueOnCapturedContext: false), str0: "Cible : ", str1: (await WindowsOps.RegQueryString(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate", "ProductVersion").ConfigureAwait(continueOnCapturedContext: false)) ?? "Windows", str2: " ").Trim();
	}

	public static async Task<ActionResult> RunUpgrade(ActionContext ctx)
	{
		string target = ctx.Settings.Windows.TargetVersion;
		ctx.Step("Vérification de la compatibilité", 5.0);
		Win11Info win11Info = await ReadInfo(ctx).ConfigureAwait(continueOnCapturedContext: false);
		if (win11Info == null)
		{
			return ActionResult.Failed("Lecture des informations Windows impossible.");
		}
		UpgradeCheck upgradeCheck = Evaluate(win11Info, target);
		if (!upgradeCheck.Compatible)
		{
			return ActionResult.Failed("Ce PC ne remplit pas les conditions de Windows 11 : " + string.Join(", ", from c in upgradeCheck.Checks
				where c.Status == CheckStatus.Probleme
				select c.Title) + ". AtelierPC ne contourne pas ces exigences.");
		}
		if (IsUpToDate(win11Info, target))
		{
			return ActionResult.Ok($"Windows 11 {win11Info.DisplayVersion} : déjà à la version {target} ou plus récente.");
		}
		double? systemFreeGb = win11Info.SystemFreeGb;
		if (systemFreeGb.HasValue && systemFreeGb.GetValueOrDefault() < 20.0)
		{
			return ActionResult.Failed($"Espace libre insuffisant sur le lecteur système ({win11Info.SystemFreeGb:0} Go, {20.0:0} Go nécessaires). Nettoyez d'abord Windows.");
		}
		ctx.Info(upgradeCheck.Path);
		string snapFile = SnapshotFile(ctx);
		if (!File.Exists(snapFile))
		{
			UpgradePolicySnapshot value = new UpgradePolicySnapshot
			{
				MachineName = ctx.MachineName,
				Date = ctx.Now(),
				TargetReleaseVersion = await WindowsOps.RegQueryDword(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate", "TargetReleaseVersion").ConfigureAwait(continueOnCapturedContext: false),
				ProductVersion = await WindowsOps.RegQueryString(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate", "ProductVersion").ConfigureAwait(continueOnCapturedContext: false),
				TargetReleaseVersionInfo = await WindowsOps.RegQueryString(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate", "TargetReleaseVersionInfo").ConfigureAwait(continueOnCapturedContext: false)
			};
			if (!ctx.Simulation)
			{
				JsonStore.Save(snapFile, value);
			}
		}
		ctx.Step("Version cible : Windows 11 " + target, 15.0);
		bool flag = await WindowsOps.RegAddString(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate", "ProductVersion", "Windows 11").ConfigureAwait(continueOnCapturedContext: false);
		if (flag)
		{
			flag = await WindowsOps.RegAddDword(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate", "TargetReleaseVersion", 1u).ConfigureAwait(continueOnCapturedContext: false);
		}
		bool flag2 = flag;
		if (flag2)
		{
			flag2 = await WindowsOps.RegAddString(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate", "TargetReleaseVersionInfo", target).ConfigureAwait(continueOnCapturedContext: false);
		}
		if (!flag2)
		{
			return ActionResult.Failed("Le Registre a refusé la stratégie de version cible.");
		}
		ctx.Step("Recherche et installation par Windows Update", 25.0);
		ActionResult wu = await PreparationActions.RunWindowsUpdate(ctx).ConfigureAwait(continueOnCapturedContext: false);
		await ctx.OpenInShell("ms-settings:windowsupdate").ConfigureAwait(continueOnCapturedContext: false);
		string text = $"Version cible {target} configurée. Si la mise à niveau n'apparaît pas encore, cliquez sur « Rechercher des mises à jour » dans Windows Update (ouvert). Une fois en {target}, utilisez « Retirer la cible ».";
		return wu.Status switch
		{
			ActionStatus.Echec => ActionResult.Warning(text + " Windows Update a signalé : " + wu.Message), 
			ActionStatus.Annule => wu, 
			_ => new ActionResult(wu.Status, wu.Message + " " + text, wu.RebootRequired), 
		};
	}

	public static async Task<ActionResult> RemoveTarget(ActionContext ctx)
	{
		string snapFile = SnapshotFile(ctx);
		UpgradePolicySnapshot snap = null;
		if (File.Exists(snapFile))
		{
			JsonStore.LoadResult<UpgradePolicySnapshot> loadResult = JsonStore.Load(snapFile, () => (UpgradePolicySnapshot)null);
			if (loadResult.Error == null)
			{
				snap = loadResult.Value;
			}
		}
		List<(bool, string)> checks = new List<(bool, string)>();
		await RestoreDword("TargetReleaseVersion", snap?.TargetReleaseVersion).ConfigureAwait(continueOnCapturedContext: false);
		await RestoreString("ProductVersion", snap?.ProductVersion).ConfigureAwait(continueOnCapturedContext: false);
		await RestoreString("TargetReleaseVersionInfo", snap?.TargetReleaseVersionInfo).ConfigureAwait(continueOnCapturedContext: false);
		ActionResult actionResult = WindowsOps.Summarize(checks, (snap == null) ? "Version cible retirée : Windows Update reprend son fonctionnement normal." : "Réglages Windows Update d'origine restaurés.");
		if (actionResult.Status == ActionStatus.Reussi && !ctx.Simulation)
		{
			try
			{
				File.Delete(snapFile);
			}
			catch (IOException)
			{
			}
			catch (UnauthorizedAccessException)
			{
			}
		}
		return actionResult;
		async Task RestoreDword(string name, uint? value)
		{
			List<(bool, string)> list = checks;
			bool item;
			if (value.HasValue)
			{
				uint valueOrDefault = value.GetValueOrDefault();
				item = await WindowsOps.RegAddDword(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate", name, valueOrDefault).ConfigureAwait(continueOnCapturedContext: false);
			}
			else
			{
				item = await WindowsOps.RegDeleteValue(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate", name).ConfigureAwait(continueOnCapturedContext: false);
			}
			list.Add((item, name));
		}
		async Task RestoreString(string name, string? value)
		{
			List<(bool, string)> list = checks;
			bool item = ((value == null) ? (await WindowsOps.RegDeleteValue(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate", name).ConfigureAwait(continueOnCapturedContext: false)) : (await WindowsOps.RegAddString(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate", name, value).ConfigureAwait(continueOnCapturedContext: false)));
			list.Add((item, name));
		}
	}
}
