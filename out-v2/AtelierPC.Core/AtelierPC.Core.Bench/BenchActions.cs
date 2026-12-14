using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;

namespace AtelierPC.Core.Bench;

public static class BenchActions
{
	public const string CpuId = "test-processeur";

	public const string RamId = "test-memoire";

	public const string DiskId = "test-disque";

	public const int DiskTestMiB = 1024;

	public static IEnumerable<ActionDefinition> Create()
	{
		yield return new ActionDefinition
		{
			Id = "test-processeur",
			Title = "Test du processeur",
			Description = "Mesure la puissance de calcul sur un cœur puis sur tous les cœurs (calculs en virgule flottante et sur des entiers). Le processeur tourne à 100 % pendant le test.",
			Page = AppPage.Tests,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Lancer",
			Cancellable = true,
			EstimatedDuration = "20 s",
			Note = "Référence : environ 1 000 points sur un cœur pour un PC de bureau récent de milieu de gamme.",
			Run = RunCpu
		};
		yield return new ActionDefinition
		{
			Id = "test-memoire",
			Title = "Test de la mémoire",
			Description = "Mesure le débit de copie de la mémoire vive et son temps d'accès.",
			Page = AppPage.Tests,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Lancer",
			Cancellable = true,
			EstimatedDuration = "10 s",
			Note = "Ne recherche pas d'erreurs : pour cela, utilisez le Diagnostic de la mémoire Windows.",
			Run = RunRam
		};
		yield return new ActionDefinition
		{
			Id = "test-disque",
			Title = "Test du disque système",
			Description = "Mesure la lecture et l'écriture séquentielles et aléatoires (4 Ko) sur un fichier temporaire de 1 Go, supprimé à la fin.",
			Page = AppPage.Tests,
			Risk = RiskLevel.ModifieLeSysteme,
			RunLabel = "Lancer",
			Cancellable = true,
			EstimatedDuration = "1 min",
			Note = "Refusé si le disque système est en mauvais état ou si l'espace libre est insuffisant.",
			Run = RunDisk
		};
	}

	private static Progress<BenchProgress> ProgressFor(ActionContext ctx)
	{
		return new Progress<BenchProgress>((BenchProgress p) =>
		{
			ctx.Progress?.Report(new ProgressInfo(p.Step, p.Percent));
		});
	}

	public static async Task<ActionResult> RunCpu(ActionContext ctx)
	{
		ctx.Step("Test du processeur", 0.0);
		CpuBenchResult r = await Task.Run(() => CpuBench.Run(ProgressFor(ctx), ctx.Token)).ConfigureAwait(continueOnCapturedContext: false);
		new BenchStore(ctx.Paths).Update(ctx.MachineName, (BenchResults b) =>
		{
			b.Cpu = r;
		});
		string message = $"Processeur : {r.SingleThread:N0} points sur un cœur, {r.MultiThread:N0} points sur {r.Threads} threads.";
		ctx.Ok(message);
		return ActionResult.Ok(message) with
		{
			Data = r
		};
	}

	public static async Task<ActionResult> RunRam(ActionContext ctx)
	{
		ctx.Step("Test de la mémoire", 0.0);
		RamBenchResult r = await Task.Run(() => RamBench.Run(ProgressFor(ctx), ctx.Token)).ConfigureAwait(continueOnCapturedContext: false);
		new BenchStore(ctx.Paths).Update(ctx.MachineName, (BenchResults b) =>
		{
			b.Ram = r;
		});
		string message = $"Mémoire : copie {r.CopyGBps:0.0} Go/s, temps d'accès {r.LatencyNs:0} ns.";
		ctx.Ok(message);
		return ActionResult.Ok(message) with
		{
			Data = r
		};
	}

	public static async Task<ActionResult> RunDisk(ActionContext ctx)
	{
		if (SmartService.FindSmartctl(ctx.Paths) != null)
		{
			ctx.Step("Vérification de la santé du disque système");
			DiskHealthEntry? diskHealthEntry = (await DiskActions.ReadHealth(ctx).ConfigureAwait(continueOnCapturedContext: false)).FirstOrDefault((DiskHealthEntry e) => e.Disk?.IsProtectedSystemDisk ?? false);
			if ((object)diskHealthEntry != null && diskHealthEntry.Evaluation.Health == DiskHealth.Mauvais)
			{
				return ActionResult.Failed("Le disque système est en mauvais état : test refusé (il écrit 1 Go). Sauvegardez d'abord les données.");
			}
		}
		if (ctx.Simulation)
		{
			ctx.MarkSimulated();
			return ActionResult.Ok("Test du disque : simulé (il écrit un fichier temporaire).");
		}
		string dir = Path.Combine(ctx.Tools.TempDir, "AtelierPC_test");
		ctx.Step($"Test du disque système (fichier temporaire de {1024} Mo)", 0.0);
		DiskBenchResult r;
		try
		{
			r = await Task.Run(() => DiskBench.Run(dir, 1024, TimeSpan.FromSeconds(5L), ProgressFor(ctx), ctx.Token)).ConfigureAwait(continueOnCapturedContext: false);
		}
		catch (IOException ex)
		{
			return ActionResult.Failed("Test du disque impossible : " + ex.Message);
		}
		finally
		{
			try
			{
				if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
				{
					Directory.Delete(dir);
				}
			}
			catch (IOException)
			{
			}
			catch (UnauthorizedAccessException)
			{
			}
		}
		new BenchStore(ctx.Paths).Update(ctx.MachineName, (BenchResults b) =>
		{
			b.Disk = r;
		});
		string message = $"Disque : lecture {r.SeqReadMBps:N0} Mo/s, écriture {r.SeqWriteMBps:N0} Mo/s · 4 Ko aléatoire : {r.Random4kReadIops:N0} IOPS en lecture ({r.Random4kReadIopsQd32:N0} à 32 requêtes), {r.Random4kWriteIops:N0} en écriture.";
		ctx.Ok(message);
		return ActionResult.Ok(message) with
		{
			Data = r
		};
	}
}
