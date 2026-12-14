using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;
using AtelierPC.Core.State;

namespace AtelierPC.Core.Actions;

public static class OptimizationActions
{
	public const string OptimizeDriveId = "optimiser-lecteur-systeme";

	public const string FastStartupId = "demarrage-rapide";

	public const string HibernationId = "hibernation";

	public const string SessionPowerKey = "HKLM\\SYSTEM\\CurrentControlSet\\Control\\Session Manager\\Power";

	public const string PowerKey = "HKLM\\SYSTEM\\CurrentControlSet\\Control\\Power";

	public static IEnumerable<ActionDefinition> Create()
	{
		yield return new ActionDefinition
		{
			Id = "optimiser-lecteur-systeme",
			Title = "Optimiser le lecteur système",
			Description = "SSD : envoie la commande TRIM (« ReTrim ») qui maintient les performances. Disque dur : défragmentation, uniquement si sa santé SMART est bonne.",
			Page = AppPage.Maintenance,
			Risk = RiskLevel.ModifieLeSysteme,
			Cancellable = false,
			EstimatedDuration = "1 min (SSD) à 1 h (disque dur)",
			Note = "Refusé en mode labo et sur un disque en mauvais état.",
			Run = RunOptimize
		};
		yield return new ActionDefinition
		{
			Id = "demarrage-rapide",
			Title = "Démarrage rapide de Windows",
			Description = "Désactive le « démarrage rapide » : l'arrêt devient un vrai arrêt. Règle beaucoup de problèmes de pilotes, de mises à jour et de double démarrage.",
			Page = AppPage.Maintenance,
			Risk = RiskLevel.ModifieLeSysteme,
			RunLabel = "Désactiver",
			Run = async (ActionContext ctx) => (await WindowsOps.RegAddDword(ctx, "HKLM\\SYSTEM\\CurrentControlSet\\Control\\Session Manager\\Power", "HiberbootEnabled", 0u).ConfigureAwait(continueOnCapturedContext: false)) ? ActionResult.Ok("Démarrage rapide désactivé.") : ActionResult.Failed("Le Registre a refusé la modification."),
			Undo = async (ActionContext ctx) => (await WindowsOps.RegAddDword(ctx, "HKLM\\SYSTEM\\CurrentControlSet\\Control\\Session Manager\\Power", "HiberbootEnabled", 1u).ConfigureAwait(continueOnCapturedContext: false)) ? ActionResult.Ok("Démarrage rapide réactivé.") : ActionResult.Failed("Le Registre a refusé la modification."),
			UndoLabel = "Réactiver",
			ReadState = async (ActionContext ctx) =>
			{
				uint? num = await WindowsOps.RegQueryDword(ctx, "HKLM\\SYSTEM\\CurrentControlSet\\Control\\Session Manager\\Power", "HiberbootEnabled").ConfigureAwait(continueOnCapturedContext: false);
				return (!num.HasValue) ? "Inconnu" : ((num.GetValueOrDefault() != 0) ? "Activé" : "Désactivé");
			}
		};
		yield return new ActionDefinition
		{
			Id = "hibernation",
			Title = "Hibernation",
			Description = "Désactive l'hibernation et supprime le fichier hiberfil.sys (souvent plusieurs Go). Désactive aussi le démarrage rapide.",
			Page = AppPage.Maintenance,
			Risk = RiskLevel.ModifieLeSysteme,
			RunLabel = "Désactiver",
			Note = "À éviter sur un portable que le client laisse souvent en veille prolongée.",
			Run = (ActionContext ctx) => Powercfg(ctx, "off", "Hibernation désactivée, fichier hiberfil.sys supprimé."),
			Undo = (ActionContext ctx) => Powercfg(ctx, "on", "Hibernation réactivée."),
			UndoLabel = "Réactiver",
			ReadState = async (ActionContext ctx) =>
			{
				uint? num = await WindowsOps.RegQueryDword(ctx, "HKLM\\SYSTEM\\CurrentControlSet\\Control\\Power", "HibernateEnabled").ConfigureAwait(continueOnCapturedContext: false);
				return (!num.HasValue) ? "Inconnue" : ((num.GetValueOrDefault() != 0) ? "Activée" : "Désactivée");
			}
		};
	}

	private static async Task<ActionResult> Powercfg(ActionContext ctx, string state, string ok)
	{
		ProcessOutcome processOutcome = await ctx.Exec(ctx.Tools.Sys32("powercfg.exe"), "/hibernate", state).ConfigureAwait(continueOnCapturedContext: false);
		if (processOutcome.Simulated)
		{
			return ActionResult.Ok("Hibernation : simulé.");
		}
		return (processOutcome.ExitCode == 0) ? ActionResult.Ok(ok) : ActionResult.Failed($"powercfg a refusé la modification (code {processOutcome.ExitCode}).");
	}

	public static async Task<ActionResult> RunOptimize(ActionContext ctx)
	{
		if (new StateStore(ctx.Paths).LoadLab(ctx.MachineName) != null)
		{
			return ActionResult.Failed("Mode labo actif : optimisation refusée pour ne pas toucher au disque d'un client branché.");
		}
		string systemDrive = (Path.GetPathRoot(ctx.Tools.WindowsDir) ?? "C:\\").TrimEnd('\\');
		bool? isSsd = null;
		if (SmartService.FindSmartctl(ctx.Paths) != null)
		{
			ctx.Step("Vérification de la santé du disque système");
			DiskHealthEntry diskHealthEntry = (await DiskActions.ReadHealth(ctx).ConfigureAwait(continueOnCapturedContext: false)).FirstOrDefault((DiskHealthEntry e) => e.Disk?.IsProtectedSystemDisk ?? false);
			if ((object)diskHealthEntry != null)
			{
				isSsd = diskHealthEntry.Smart.IsSsd;
				if (diskHealthEntry.Evaluation.Health == DiskHealth.Mauvais)
				{
					return ActionResult.Failed("Le disque système est en mauvais état : optimisation refusée. Sauvegardez les données.");
				}
				if (!diskHealthEntry.Smart.IsSsd && diskHealthEntry.Evaluation.Health == DiskHealth.Prudence)
				{
					return ActionResult.Failed("Le disque dur système montre des signes d'usure : défragmentation refusée (elle le solliciterait fortement).");
				}
			}
		}
		else
		{
			ctx.Warn("smartctl.exe absent : la santé du disque n'a pas pu être vérifiée.");
		}
		DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(19, 2);
		defaultInterpolatedStringHandler.AppendLiteral("Optimisation de ");
		defaultInterpolatedStringHandler.AppendFormatted(systemDrive);
		defaultInterpolatedStringHandler.AppendLiteral(" (");
		string value;
		if (isSsd.HasValue)
		{
			value = ((isSsd != true) ? "disque dur : défragmentation" : "SSD : TRIM");
		}
		else
		{
			value = "type choisi par Windows";
		}
		defaultInterpolatedStringHandler.AppendFormatted(value);
		defaultInterpolatedStringHandler.AppendLiteral(")");
		ctx.Step(defaultInterpolatedStringHandler.ToStringAndClear());
		ProcessOutcome processOutcome = await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("defrag.exe"), new string[4] { systemDrive, "/O", "/U", "/V" })
		{
			Timeout = TimeSpan.FromHours(4)
		}, trackPercent: true).ConfigureAwait(continueOnCapturedContext: false);
		if (processOutcome.Simulated)
		{
			return ActionResult.Ok("Optimisation : simulée.");
		}
		return (processOutcome.ExitCode == 0) ? ActionResult.Ok("Lecteur " + systemDrive + " optimisé.") : ActionResult.Failed($"L'optimisation a échoué (code {processOutcome.ExitCode}).");
	}
}
