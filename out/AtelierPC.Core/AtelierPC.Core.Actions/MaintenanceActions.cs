using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;
using AtelierPC.Core.State;

namespace AtelierPC.Core.Actions;

public static class MaintenanceActions
{
	public static readonly Guid HighPerformanceScheme = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");

	public static IEnumerable<ActionDefinition> Create()
	{
		yield return new ActionDefinition
		{
			Id = "reparer-windows",
			Title = "Réparer Windows",
			Description = "Analyse et répare l'image de Windows (DISM ScanHealth puis RestoreHealth), puis les fichiers système (SFC).",
			Page = AppPage.Maintenance,
			Risk = RiskLevel.ModifieLeSysteme,
			EstimatedDuration = "15 à 45 min",
			Confirmation = "La réparation peut durer jusqu'à 45 minutes et ne peut pas être interrompue sans risque. Continuer ?",
			Run = RepairWindows
		};
		yield return new ActionDefinition
		{
			Id = "nettoyer-windows",
			Title = "Nettoyer Windows",
			Description = "Vide les fichiers temporaires, la corbeille et le cache DNS, puis nettoie les composants Windows. Ne touche pas aux documents.",
			Page = AppPage.Maintenance,
			Risk = RiskLevel.ModifieLeSysteme,
			EstimatedDuration = "5 à 20 min",
			Confirmation = "La corbeille sera vidée définitivement. Continuer ?",
			Run = CleanWindows
		};
		yield return new ActionDefinition
		{
			Id = "nettoyage-de-disque",
			Title = "Nettoyage de disque",
			Description = "Ouvre l'outil Windows pour choisir vous-même les éléments à nettoyer.",
			Page = AppPage.Maintenance,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Ouvrir",
			Run = async (ActionContext ctx) =>
			{
				await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("cleanmgr.exe"), Array.Empty<string>())
				{
					Detached = true,
					ReadOnly = true
				}).ConfigureAwait(continueOnCapturedContext: false);
				return ActionResult.Ok("Nettoyage de disque ouvert.");
			}
		};
		yield return new ActionDefinition
		{
			Id = "reinitialiser-windows-update",
			Title = "Réinitialiser Windows Update",
			Description = "Arrête les services de mise à jour et renomme leurs caches (SoftwareDistribution, catroot2). Utile quand les mises à jour restent bloquées.",
			Page = AppPage.Maintenance,
			Risk = RiskLevel.Sensible,
			Note = "Redémarrage conseillé ensuite",
			Confirmation = "L'historique des mises à jour affiché par Windows sera remis à zéro (les mises à jour installées restent en place). Continuer ?",
			Run = ResetWindowsUpdate
		};
		yield return new ActionDefinition
		{
			Id = "spouleur-redemarrer",
			Title = "Redémarrer le spouleur d'impression",
			Description = "Redémarre le service d'impression. Les documents en attente sont conservés.",
			Page = AppPage.Maintenance,
			Risk = RiskLevel.ModifieLeSysteme,
			Run = async (ActionContext ctx) =>
			{
				ctx.Step("Redémarrage du spouleur");
				return (await WindowsOps.StopService(ctx, "Spooler").ConfigureAwait(continueOnCapturedContext: false) & await WindowsOps.StartService(ctx, "Spooler").ConfigureAwait(continueOnCapturedContext: false)) ? ActionResult.Ok("Spouleur d'impression redémarré.") : ActionResult.Failed("Le spouleur n'a pas pu être redémarré.");
			}
		};
		yield return new ActionDefinition
		{
			Id = "spouleur-vider",
			Title = "Vider la file d'impression",
			Description = "Arrête le spouleur, supprime les impressions bloquées, puis le redémarre.",
			Page = AppPage.Maintenance,
			Risk = RiskLevel.Sensible,
			Confirmation = "Tous les documents en attente d'impression seront supprimés. Continuer ?",
			Run = PurgeSpooler
		};
		yield return new ActionDefinition
		{
			Id = "performances-secteur",
			Title = "Performances sur secteur",
			Description = "Active le plan « Performances élevées » et désactive la mise en veille et l'arrêt des disques sur secteur. Réglages d'origine sauvegardés sur la clé.",
			Page = AppPage.Maintenance,
			Risk = RiskLevel.ModifieLeSysteme,
			RunLabel = "Activer",
			Run = EnablePerformance,
			Undo = RestorePerformance,
			UndoLabel = "Rétablir",
			ReadState = async (ActionContext ctx) => (await WindowsOps.ReadActiveScheme(ctx).ConfigureAwait(continueOnCapturedContext: false) == HighPerformanceScheme) ? "Actif" : "Inactif"
		};
	}

	public static async Task<ActionResult> RepairWindows(ActionContext ctx)
	{
		string dism = ctx.Tools.Sys32("dism.exe");
		List<ActionResult> results = new List<ActionResult>();
		ctx.Step("Étape 1/3 : DISM ScanHealth (analyse de l'image)", 0.0);
		ProcessOutcome processOutcome = await ctx.Exec(new ProcessSpec(dism, new string[3] { "/Online", "/Cleanup-Image", "/ScanHealth" })
		{
			Timeout = TimeSpan.FromHours(1)
		}, trackPercent: true).ConfigureAwait(continueOnCapturedContext: false);
		results.Add(processOutcome.Simulated ? ActionResult.Ok("ScanHealth simulé.") : ExitCodes.Dism(processOutcome.ExitCode, "DISM ScanHealth"));
		ctx.Step("Étape 2/3 : DISM RestoreHealth (réparation de l'image)", 0.0);
		ProcessOutcome processOutcome2 = await ctx.Exec(new ProcessSpec(dism, new string[3] { "/Online", "/Cleanup-Image", "/RestoreHealth" })
		{
			Timeout = TimeSpan.FromHours(2)
		}, trackPercent: true).ConfigureAwait(continueOnCapturedContext: false);
		results.Add(processOutcome2.Simulated ? ActionResult.Ok("RestoreHealth simulé.") : ExitCodes.Dism(processOutcome2.ExitCode, "DISM RestoreHealth"));
		ctx.Step("Étape 3/3 : SFC (vérification des fichiers système)", 0.0);
		ProcessOutcome processOutcome3 = await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("sfc.exe"), new string[1] { "/scannow" })
		{
			Encoding = OutputEncoding.Utf16,
			Timeout = TimeSpan.FromHours(1)
		}, trackPercent: true).ConfigureAwait(continueOnCapturedContext: false);
		results.Add(processOutcome3.Simulated ? ActionResult.Ok("SFC simulé.") : ExitCodes.Sfc(processOutcome3.ExitCode));
		foreach (ActionResult item in results)
		{
			Log(ctx, item);
		}
		return ActionResult.Combine(results, "Windows a été analysé et réparé si nécessaire.");
	}

	public static async Task<ActionResult> CleanWindows(ActionContext ctx)
	{
		List<ActionResult> results = new List<ActionResult>();
		long freed = 0L;
		int skipped = 0;
		IEnumerable<string> enumerable = new string[2]
		{
			ctx.Tools.TempDir,
			Path.Combine(ctx.Tools.WindowsDir, "Temp")
		}.Select((string d) => d.TrimEnd(Path.DirectorySeparatorChar)).Distinct(StringComparer.OrdinalIgnoreCase);
		foreach (string dir in enumerable)
		{
			ctx.Step("Fichiers temporaires : " + dir);
			string[] excluded = new string[4]
			{
				ctx.Scripts.Directory,
				ctx.Paths.DataRoot,
				ctx.Paths.Root,
				Path.Combine(ctx.Tools.TempDir, ".net")
			};
			TempCleaner.Outcome outcome = await Task.Run(() => TempCleaner.Clean(dir, ctx.Simulation, ctx.Token, excluded), ctx.Token).ConfigureAwait(continueOnCapturedContext: false);
			if (ctx.Simulation)
			{
				ctx.MarkSimulated();
			}
			freed += outcome.FreedBytes;
			skipped += outcome.SkippedFiles;
			ctx.Info($"{outcome.DeletedFiles} élément(s) {(ctx.Simulation ? "à supprimer" : "supprimé(s)")}, {outcome.SkippedFiles} en cours d'utilisation ignoré(s).");
		}
		ctx.Step("Corbeille");
		List<ActionResult> list = results;
		list.Add((await ctx.RunScript("EmptyRecycleBin.ps1").ConfigureAwait(continueOnCapturedContext: false)).ToActionResult("Corbeille"));
		ctx.Step("Cache DNS");
		results.Add(((await ctx.Exec(ctx.Tools.Sys32("ipconfig.exe"), "/flushdns").ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0) ? ActionResult.Ok("Cache DNS vidé.") : ActionResult.Warning("Le cache DNS n'a pas pu être vidé."));
		ctx.Step("Nettoyage des composants Windows (DISM)", 0.0);
		ProcessOutcome processOutcome = await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("dism.exe"), new string[3] { "/Online", "/Cleanup-Image", "/StartComponentCleanup" })
		{
			Timeout = TimeSpan.FromHours(1)
		}, trackPercent: true).ConfigureAwait(continueOnCapturedContext: false);
		ActionResult actionResult = (processOutcome.Simulated ? ActionResult.Ok("Composants : simulé.") : ExitCodes.Dism(processOutcome.ExitCode, "Nettoyage des composants"));
		results.Add((actionResult.Status == ActionStatus.Echec) ? ActionResult.Warning(actionResult.Message) : actionResult);
		foreach (ActionResult item in results)
		{
			Log(ctx, item);
		}
		string text = TempCleaner.FormatBytes(freed) + " de fichiers temporaires " + (ctx.Simulation ? "à libérer (simulation)" : "libérés") + ((skipped > 0) ? $", {skipped} fichier(s) en cours d'utilisation conservé(s)." : ".");
		ActionResult actionResult2 = ActionResult.Combine(results, "Nettoyage terminé.");
		return actionResult2 with
		{
			Message = ((actionResult2.Status == ActionStatus.Reussi) ? text : (text + " " + actionResult2.Message))
		};
	}

	public static async Task<ActionResult> ResetWindowsUpdate(ActionContext ctx)
	{
		string[] services = new string[3] { "wuauserv", "bits", "cryptsvc" };
		List<string> wasRunning = new List<string>();
		string[] array = services;
		foreach (string s in array)
		{
			if (await WindowsOps.IsServiceRunning(ctx, s).ConfigureAwait(continueOnCapturedContext: false) == true)
			{
				wasRunning.Add(s);
			}
		}
		List<string> problems = new List<string>();
		string stamp = ctx.Now().ToString("yyyyMMdd_HHmmss");
		try
		{
			ctx.Step("Arrêt des services Windows Update");
			array = services;
			foreach (string s in array)
			{
				if (!(await WindowsOps.StopService(ctx, s).ConfigureAwait(continueOnCapturedContext: false)))
				{
					problems.Add("arrêt de " + s);
				}
			}
			(string, string)[] array2 = new (string, string)[2]
			{
				(Path.Combine(ctx.Tools.WindowsDir, "SoftwareDistribution"), "SoftwareDistribution"),
				(Path.Combine(ctx.Tools.WindowsDir, "System32", "catroot2"), "catroot2")
			};
			for (int k = 0; k < array2.Length; k++)
			{
				var (text, text2) = array2[k];
				ctx.Step("Renommage de " + text2);
				string text3 = text + ".AtelierPC_" + stamp;
				if (ctx.Simulation)
				{
					ctx.MarkSimulated();
					ctx.Info("[SIMULATION] " + text + " → " + text3);
					continue;
				}
				if (!Directory.Exists(text))
				{
					ctx.Info(text2 + " absent : rien à renommer.");
					continue;
				}
				try
				{
					Directory.Move(text, text3);
					ctx.Ok(text2 + " renommé en " + Path.GetFileName(text3) + ".");
				}
				catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
				{
					problems.Add($"renommage de {text2} ({ex.Message})");
					ctx.Error(text2 + " n'a pas pu être renommé : " + ex.Message);
				}
			}
		}
		finally
		{
			ctx.Step("Redémarrage des services");
			foreach (string s in wasRunning)
			{
				if (!(await WindowsOps.StartService(ctx, s).ConfigureAwait(continueOnCapturedContext: false)))
				{
					problems.Add("redémarrage de " + s);
				}
			}
		}
		return (problems.Count == 0) ? ActionResult.Ok("Windows Update réinitialisé. Redémarrez le poste avant de relancer les mises à jour.", reboot: true) : ActionResult.Warning("Réinitialisation incomplète : " + string.Join(", ", problems) + ". Redémarrez le poste puis réessayez.");
	}

	public static async Task<ActionResult> PurgeSpooler(ActionContext ctx)
	{
		ctx.Step("Arrêt du spouleur");
		if (!(await WindowsOps.StopService(ctx, "Spooler").ConfigureAwait(continueOnCapturedContext: false)))
		{
			return ActionResult.Failed("Le spouleur n'a pas pu être arrêté : file non vidée.");
		}
		int deleted = 0;
		int locked = 0;
		string path = Path.Combine(ctx.Tools.WindowsDir, "System32", "spool", "PRINTERS");
		try
		{
			ctx.Step("Suppression des impressions bloquées");
			if (Directory.Exists(path))
			{
				foreach (string item in Directory.EnumerateFiles(path))
				{
					if (ctx.Simulation)
					{
						ctx.MarkSimulated();
						deleted++;
						continue;
					}
					try
					{
						File.Delete(item);
						deleted++;
					}
					catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
					{
						locked++;
					}
				}
			}
		}
		finally
		{
			ctx.Step("Redémarrage du spouleur");
			await WindowsOps.StartService(ctx, "Spooler").ConfigureAwait(continueOnCapturedContext: false);
		}
		bool flag = ctx.Simulation;
		if (!flag)
		{
			flag = await WindowsOps.IsServiceRunning(ctx, "Spooler").ConfigureAwait(continueOnCapturedContext: false) == true;
		}
		if (!flag)
		{
			return ActionResult.Failed($"{deleted} fichier(s) supprimé(s), mais le spouleur n'a pas redémarré.");
		}
		return (locked == 0) ? ActionResult.Ok($"File d'impression vidée ({deleted} fichier(s)) et spouleur redémarré.") : ActionResult.Warning($"{deleted} fichier(s) supprimé(s), {locked} verrouillé(s).");
	}

	public static async Task<ActionResult> EnablePerformance(ActionContext ctx)
	{
		StateStore store = new StateStore(ctx.Paths);
		string hp = HighPerformanceScheme.ToString();
		if (store.LoadPerformance(ctx.MachineName) == null)
		{
			ctx.Step("Sauvegarde des réglages d'origine");
			PerformanceSnapshot performanceSnapshot = new PerformanceSnapshot
			{
				MachineName = ctx.MachineName,
				CreatedAt = ctx.Now(),
				PowerScheme = await WindowsOps.ReadActiveScheme(ctx).ConfigureAwait(continueOnCapturedContext: false),
				StandbyAcSeconds = (await WindowsOps.ReadPowerSetting(ctx, hp, "SUB_SLEEP", "STANDBYIDLE").ConfigureAwait(continueOnCapturedContext: false))?.Item1,
				DiskAcSeconds = (await WindowsOps.ReadPowerSetting(ctx, hp, "SUB_DISK", "DISKIDLE").ConfigureAwait(continueOnCapturedContext: false))?.Item1
			};
			if (!performanceSnapshot.PowerScheme.HasValue)
			{
				return ActionResult.Failed("Impossible de lire le plan d'alimentation actuel : rien n'a été modifié.");
			}
			if (!ctx.Simulation)
			{
				store.SavePerformance(performanceSnapshot);
			}
		}
		else
		{
			ctx.Info("Réglages d'origine déjà sauvegardés : ils sont conservés.");
		}
		ctx.Step("Application du profil Performances");
		return WindowsOps.Summarize(new List<(bool, string)>
		{
			(await WindowsOps.SetPowerAc(ctx, hp, "SUB_SLEEP", "STANDBYIDLE", 0u).ConfigureAwait(continueOnCapturedContext: false), "veille sur secteur"),
			(await WindowsOps.SetPowerAc(ctx, hp, "SUB_DISK", "DISKIDLE", 0u).ConfigureAwait(continueOnCapturedContext: false), "arrêt des disques sur secteur"),
			(await WindowsOps.ActivateScheme(ctx, hp).ConfigureAwait(continueOnCapturedContext: false), "plan Performances élevées (absent sur certains portables récents)")
		}, "Profil Performances activé. « Rétablir » remet les réglages d'origine.");
	}

	public static async Task<ActionResult> RestorePerformance(ActionContext ctx)
	{
		StateStore store = new StateStore(ctx.Paths);
		PerformanceSnapshot snap = store.LoadPerformance(ctx.MachineName);
		if (snap == null)
		{
			ctx.Step("Aucun réglage sauvegardé : retour au plan Équilibré");
			return (await WindowsOps.ActivateScheme(ctx, "SCHEME_BALANCED").ConfigureAwait(continueOnCapturedContext: false)) ? ActionResult.Ok("Plan Équilibré activé (aucun réglage d'origine n'était sauvegardé pour ce poste).") : ActionResult.Failed("Impossible d'activer le plan Équilibré.");
		}
		ctx.Step("Restauration des réglages d'origine");
		string hp = HighPerformanceScheme.ToString();
		List<(bool, string)> checks = new List<(bool, string)>();
		uint? standbyAcSeconds = snap.StandbyAcSeconds;
		if (standbyAcSeconds.HasValue)
		{
			uint valueOrDefault = standbyAcSeconds.GetValueOrDefault();
			List<(bool, string)> list = checks;
			list.Add((await WindowsOps.SetPowerAc(ctx, hp, "SUB_SLEEP", "STANDBYIDLE", valueOrDefault).ConfigureAwait(continueOnCapturedContext: false), "veille du plan Performances"));
		}
		standbyAcSeconds = snap.DiskAcSeconds;
		if (standbyAcSeconds.HasValue)
		{
			uint valueOrDefault2 = standbyAcSeconds.GetValueOrDefault();
			List<(bool, string)> list = checks;
			list.Add((await WindowsOps.SetPowerAc(ctx, hp, "SUB_DISK", "DISKIDLE", valueOrDefault2).ConfigureAwait(continueOnCapturedContext: false), "disques du plan Performances"));
		}
		Guid? powerScheme = snap.PowerScheme;
		if (powerScheme.HasValue)
		{
			Guid valueOrDefault3 = powerScheme.GetValueOrDefault();
			List<(bool, string)> list = checks;
			list.Add((await WindowsOps.ActivateScheme(ctx, valueOrDefault3.ToString()).ConfigureAwait(continueOnCapturedContext: false), "plan d'origine"));
		}
		ActionResult actionResult = WindowsOps.Summarize(checks, "Réglages d'alimentation d'origine rétablis.");
		if (actionResult.Status == ActionStatus.Reussi && !ctx.Simulation)
		{
			store.DeletePerformance(ctx.MachineName);
		}
		return actionResult;
	}

	private static void Log(ActionContext ctx, ActionResult r)
	{
		if (r.Status == ActionStatus.Reussi)
		{
			ctx.Ok(r.Message);
		}
		else if (r.Status == ActionStatus.ReussiAvecAvertissements)
		{
			ctx.Warn(r.Message);
		}
		else if (r.Status == ActionStatus.Echec)
		{
			ctx.Error(r.Message);
		}
	}
}
