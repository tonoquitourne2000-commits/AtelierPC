using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Info;
using AtelierPC.Core.Model;
using AtelierPC.Core.State;

namespace AtelierPC.Core.Actions;

public static class RecoveryActions
{
	public static IEnumerable<ActionDefinition> Create()
	{
		yield return new ActionDefinition
		{
			Id = "mode-labo-activer",
			Title = "Activer le mode labo",
			Description = "Désactive le montage automatique, laisse les nouveaux disques hors ligne (SAN OfflineAll), désactive le TRIM, la veille et l'arrêt des disques sur secteur.",
			Page = AppPage.Recuperation,
			Risk = RiskLevel.ModifieLeSysteme,
			RunLabel = "Activer le mode labo",
			Confirmation = "Le mode labo va modifier des réglages de Windows. L'état d'origine est sauvegardé sur la clé et pourra être restauré. Ces réglages ne remplacent pas un bloqueur d'écriture matériel. Continuer ?",
			Run = EnableLabMode
		};
		yield return new ActionDefinition
		{
			Id = "mode-labo-desactiver",
			Title = "Revenir à l'état d'origine",
			Description = "Restaure exactement les réglages sauvegardés avant le mode labo.",
			Page = AppPage.Recuperation,
			Risk = RiskLevel.Sensible,
			RunLabel = "Revenir à l'état d'origine",
			Confirmation = "Débranchez d'abord les disques des clients : une fois le montage automatique réactivé, Windows pourra écrire dessus. Continuer ?",
			Run = DisableLabMode
		};
		yield return new ActionDefinition
		{
			Id = "disque-lecture-seule",
			Title = "Mettre en ligne en lecture seule",
			Description = "Passe le disque en lecture seule puis le met en ligne, pour lire ses fichiers sans risque d'écriture par Windows.",
			Page = AppPage.Recuperation,
			Risk = RiskLevel.ModifieLeSysteme,
			Input = ActionInputKind.Disk,
			Run = (ActionContext ctx) => DiskCommand(ctx, "Disque mis en ligne en lecture seule.", "attributes disk set readonly", "online disk noerr")
		};
		yield return new ActionDefinition
		{
			Id = "disque-hors-ligne",
			Title = "Mettre hors ligne",
			Description = "Met le disque hors ligne : Windows ne peut plus y accéder.",
			Page = AppPage.Recuperation,
			Risk = RiskLevel.ModifieLeSysteme,
			Input = ActionInputKind.Disk,
			Run = (ActionContext ctx) => DiskCommand(ctx, "Disque mis hors ligne.", "offline disk noerr")
		};
		yield return new ActionDefinition
		{
			Id = "disque-ecriture-autorisee",
			Title = "Autoriser l'écriture",
			Description = "Retire l'attribut lecture seule du disque.",
			Page = AppPage.Recuperation,
			Risk = RiskLevel.Sensible,
			Input = ActionInputKind.Disk,
			Confirmation = "Windows pourra de nouveau écrire sur ce disque. À ne faire que lorsque la récupération est terminée. Continuer ?",
			Run = (ActionContext ctx) => DiskCommand(ctx, "Écriture autorisée sur le disque.", "attributes disk clear readonly")
		};
	}

	public static Task<LabSnapshot> ReadCurrentState(ActionContext ctx)
	{
		return WindowsOps.ReadLabState(ctx, ctx.Technician);
	}

	public static async Task<List<DiskInfo>> ReadDisks(ActionContext ctx)
	{
		ScriptRunResult scriptRunResult = await ctx.RunScript("Disks.ps1", null, readOnly: true, null, null, quiet: true).ConfigureAwait(continueOnCapturedContext: false);
		List<DiskInfo> result;
		if (scriptRunResult.Json.Count <= 0)
		{
			result = new List<DiskInfo>();
		}
		else
		{
			IReadOnlyList<string> json = scriptRunResult.Json;
			result = DiskInfo.ListFromJson(json[json.Count - 1]);
		}
		return result;
	}

	public static async Task<ActionResult> EnableLabMode(ActionContext ctx)
	{
		StateStore store = new StateStore(ctx.Paths);
		LabSnapshot labSnapshot = store.LoadLab(ctx.MachineName);
		LabSnapshot origin;
		if (labSnapshot != null)
		{
			ctx.Info($"Mode labo déjà activé le {labSnapshot.CreatedAt:dd/MM à HH:mm} : l'état d'origine sauvegardé est conservé, les réglages sont réappliqués.");
			origin = labSnapshot;
		}
		else
		{
			ctx.Step("Sauvegarde de l'état d'origine sur la clé", 5.0);
			origin = await WindowsOps.ReadLabState(ctx, ctx.Technician).ConfigureAwait(continueOnCapturedContext: false);
			if (!ctx.Simulation)
			{
				try
				{
					store.SaveLab(origin);
				}
				catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
				{
					return ActionResult.Failed("L'état d'origine n'a pas pu être sauvegardé (" + ex.Message + ") : rien n'a été modifié.");
				}
			}
			ctx.Ok($"État d'origine sauvegardé : montage automatique {(WindowsOps.AutomountEnabled(origin) ? "activé" : "désactivé")}, SAN {SanPolicyNames.Describe(origin.SanPolicy)}, veille {WindowsOps.DescribeSeconds(origin.StandbyAcSeconds)}.");
		}
		List<(bool, string)> checks = new List<(bool, string)>();
		ctx.Step("Montage automatique et politique SAN", 25.0);
		checks.Add(((await WindowsOps.Diskpart(ctx, "automount disable", "san policy=offlineall").ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0, "montage automatique / SAN"));
		ctx.Step("Désactivation du TRIM", 55.0);
		List<(bool, string)> list = checks;
		list.Add((await WindowsOps.SetTrimDisabled(ctx, "NTFS", disabled: true).ConfigureAwait(continueOnCapturedContext: false), "TRIM NTFS"));
		if (origin.TrimRefsDisabled.HasValue)
		{
			list = checks;
			list.Add((await WindowsOps.SetTrimDisabled(ctx, "ReFS", disabled: true).ConfigureAwait(continueOnCapturedContext: false), "TRIM ReFS"));
		}
		ctx.Step("Veille et arrêt des disques sur secteur", 80.0);
		Guid? powerScheme = origin.PowerScheme;
		if (powerScheme.HasValue)
		{
			string scheme = powerScheme.GetValueOrDefault().ToString();
			list = checks;
			list.Add((await WindowsOps.SetPowerAc(ctx, scheme, "SUB_SLEEP", "STANDBYIDLE", 0u).ConfigureAwait(continueOnCapturedContext: false), "veille"));
			list = checks;
			list.Add((await WindowsOps.SetPowerAc(ctx, scheme, "SUB_DISK", "DISKIDLE", 0u).ConfigureAwait(continueOnCapturedContext: false), "arrêt des disques"));
			list = checks;
			list.Add((await WindowsOps.ActivateScheme(ctx, scheme).ConfigureAwait(continueOnCapturedContext: false), "application du plan d'alimentation"));
		}
		else
		{
			checks.Add((false, "veille (plan d'alimentation illisible)"));
		}
		ctx.ReportPercent(100.0);
		return WindowsOps.Summarize(checks, "Mode labo actif. Pensez à revenir à l'état d'origine avant de rendre le poste.");
	}

	public static async Task<ActionResult> DisableLabMode(ActionContext ctx)
	{
		StateStore store = new StateStore(ctx.Paths);
		LabSnapshot snap = store.LoadLab(ctx.MachineName);
		List<(bool, string)> checks = new List<(bool, string)>();
		if (snap == null)
		{
			ctx.Warn("Aucun état d'origine sauvegardé pour ce poste : application des valeurs par défaut de Windows.");
			ctx.Step("Valeurs par défaut", 20.0);
			checks.Add(((await WindowsOps.Diskpart(ctx, "san policy=onlineall", "automount enable").ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0, "montage automatique / SAN"));
			List<(bool, string)> list = checks;
			list.Add((await WindowsOps.SetTrimDisabled(ctx, "NTFS", disabled: false).ConfigureAwait(continueOnCapturedContext: false), "TRIM NTFS"));
			ActionResult actionResult = WindowsOps.Summarize(checks, "Valeurs par défaut de Windows appliquées (montage automatique, SAN OnlineAll, TRIM). La veille n'a pas été modifiée.");
			return (actionResult.Status == ActionStatus.Reussi) ? ActionResult.Warning(actionResult.Message) : actionResult;
		}
		ctx.Step($"Restauration de l'état sauvegardé le {snap.CreatedAt:dd/MM à HH:mm}", 10.0);
		string text = (WindowsOps.AutomountEnabled(snap) ? "automount enable" : "automount disable");
		if (snap.SanPolicy == 4)
		{
			checks.Add(((await WindowsOps.Diskpart(ctx, text).ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0, "montage automatique"));
			List<(bool, string)> list = checks;
			list.Add((await WindowsOps.RegAddDword(ctx, "HKLM\\SYSTEM\\CurrentControlSet\\Services\\partmgr\\Parameters", "SanPolicy", 4u).ConfigureAwait(continueOnCapturedContext: false), "politique SAN"));
		}
		else
		{
			string text2 = SanPolicyNames.DiskpartArgument(snap.SanPolicy);
			checks.Add(((await WindowsOps.Diskpart(ctx, "san policy=" + text2, text).ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0, "montage automatique / SAN"));
		}
		ctx.Step("TRIM", 50.0);
		bool? trimNtfsDisabled = snap.TrimNtfsDisabled;
		if (trimNtfsDisabled.HasValue)
		{
			bool valueOrDefault = trimNtfsDisabled == true;
			List<(bool, string)> list = checks;
			list.Add((await WindowsOps.SetTrimDisabled(ctx, "NTFS", valueOrDefault).ConfigureAwait(continueOnCapturedContext: false), "TRIM NTFS"));
		}
		trimNtfsDisabled = snap.TrimRefsDisabled;
		if (trimNtfsDisabled.HasValue)
		{
			bool valueOrDefault2 = trimNtfsDisabled == true;
			List<(bool, string)> list = checks;
			list.Add((await WindowsOps.SetTrimDisabled(ctx, "ReFS", valueOrDefault2).ConfigureAwait(continueOnCapturedContext: false), "TRIM ReFS"));
		}
		ctx.Step("Alimentation", 75.0);
		Guid? powerScheme = snap.PowerScheme;
		if (powerScheme.HasValue)
		{
			string scheme = powerScheme.GetValueOrDefault().ToString();
			uint? standbyAcSeconds = snap.StandbyAcSeconds;
			List<(bool, string)> list;
			if (standbyAcSeconds.HasValue)
			{
				uint valueOrDefault3 = standbyAcSeconds.GetValueOrDefault();
				list = checks;
				list.Add((await WindowsOps.SetPowerAc(ctx, scheme, "SUB_SLEEP", "STANDBYIDLE", valueOrDefault3).ConfigureAwait(continueOnCapturedContext: false), "veille"));
			}
			standbyAcSeconds = snap.DiskAcSeconds;
			if (standbyAcSeconds.HasValue)
			{
				uint valueOrDefault4 = standbyAcSeconds.GetValueOrDefault();
				list = checks;
				list.Add((await WindowsOps.SetPowerAc(ctx, scheme, "SUB_DISK", "DISKIDLE", valueOrDefault4).ConfigureAwait(continueOnCapturedContext: false), "arrêt des disques"));
			}
			list = checks;
			list.Add((await WindowsOps.ActivateScheme(ctx, scheme).ConfigureAwait(continueOnCapturedContext: false), "plan d'alimentation"));
		}
		ctx.ReportPercent(100.0);
		ActionResult actionResult2 = WindowsOps.Summarize(checks, "État d'origine restauré : le mode labo est désactivé.");
		if (actionResult2.Status == ActionStatus.Reussi && !ctx.Simulation)
		{
			store.DeleteLab(ctx.MachineName);
		}
		else if (actionResult2.Status != ActionStatus.Reussi)
		{
			ctx.Warn("L'état d'origine reste sauvegardé : vous pouvez relancer la restauration.");
		}
		return actionResult2;
	}

	private static async Task<ActionResult> DiskCommand(ActionContext ctx, string okMessage, params string[] commands)
	{
		int? diskNumber = ctx.Inputs.DiskNumber;
		if (diskNumber.HasValue)
		{
			int n = diskNumber.GetValueOrDefault();
			if (n >= 0)
			{
				DiskInfo disk = (await ReadDisks(ctx).ConfigureAwait(continueOnCapturedContext: false)).FirstOrDefault((DiskInfo d) => d.Number == n);
				if (disk == null)
				{
					return ActionResult.Failed($"Le disque {n} n'est plus détecté. Actualisez la liste.");
				}
				if (disk.IsProtectedSystemDisk)
				{
					return ActionResult.Failed($"Le disque {n} porte Windows : action refusée.");
				}
				ctx.Step(disk.Describe() ?? "");
				List<string> list = new List<string> { $"select disk {n}" };
				list.AddRange(commands);
				ProcessOutcome processOutcome = await WindowsOps.Diskpart(ctx, list.ToArray()).ConfigureAwait(continueOnCapturedContext: false);
				return (processOutcome.ExitCode == 0) ? ActionResult.Ok(okMessage + " (" + disk.Describe() + ")") : ActionResult.Failed("diskpart a échoué (code " + ExitCodes.Describe(processOutcome.ExitCode) + "). Voir le journal.");
			}
		}
		return ActionResult.Failed("Aucun disque sélectionné.");
	}
}
