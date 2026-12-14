using AtelierPC.Core.Disks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;

namespace AtelierPC.Core.Bench;

/// <summary>Tests de performance du processeur, de la mémoire et du disque (page Tests et benchmarks).</summary>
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
            Id = CpuId,
            Title = "Test du processeur",
            Description = "Mesure la puissance de calcul sur un cœur puis sur tous les cœurs (calculs en virgule flottante et sur des entiers). Le processeur tourne à 100 % pendant le test.",
            Page = AppPage.Tests,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Lancer",
            Cancellable = true,
            EstimatedDuration = "20 s",
            Note = "Référence : environ 1 000 points sur un cœur pour un PC de bureau récent de milieu de gamme.",
            Run = RunCpu,
        };
        yield return new ActionDefinition
        {
            Id = RamId,
            Title = "Test de la mémoire",
            Description = "Mesure le débit de copie de la mémoire vive et son temps d'accès.",
            Page = AppPage.Tests,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Lancer",
            Cancellable = true,
            EstimatedDuration = "10 s",
            Note = "Ne recherche pas d'erreurs : pour cela, utilisez le Diagnostic de la mémoire Windows.",
            Run = RunRam,
        };
        yield return new ActionDefinition
        {
            Id = DiskId,
            Title = "Test du disque",
            Description = "Mesure la lecture et l'écriture séquentielles et aléatoires (4 Ko) sur un fichier temporaire de 1 Go, supprimé à la fin. Disque système par défaut, ou lecteur choisi dans la page Tests.",
            Page = AppPage.Tests,
            Risk = RiskLevel.ModifieLeSysteme,
            RunLabel = "Lancer",
            Cancellable = true,
            EstimatedDuration = "1 min",
            Note = "Écrit un fichier temporaire : refusé si le disque est en mauvais état (ou à surveiller, pour un autre disque que celui de Windows), protégé en écriture, ou trop plein.",
            Run = RunDisk,
        };
    }

    private static Progress<BenchProgress> ProgressFor(ActionContext ctx) =>
        new(p => ctx.Progress?.Report(new ProgressInfo(p.Step, p.Percent)));

    public static async Task<ActionResult> RunCpu(ActionContext ctx)
    {
        ctx.Step("Test du processeur", 0);
        var r = await Task.Run(() => CpuBench.Run(ProgressFor(ctx), ctx.Token)).ConfigureAwait(false);
        new BenchStore(ctx.Paths).Update(ctx.MachineName, b => b.Cpu = r);
        var msg = $"Processeur : {r.SingleThread:N0} points sur un cœur, {r.MultiThread:N0} points sur {r.Threads} threads.";
        ctx.Ok(msg);
        return ActionResult.Ok(msg) with { Data = r };
    }

    public static async Task<ActionResult> RunRam(ActionContext ctx)
    {
        ctx.Step("Test de la mémoire", 0);
        var r = await Task.Run(() => RamBench.Run(ProgressFor(ctx), ctx.Token)).ConfigureAwait(false);
        new BenchStore(ctx.Paths).Update(ctx.MachineName, b => b.Ram = r);
        var msg = $"Mémoire : copie {r.CopyGBps:0.0} Go/s, temps d'accès {r.LatencyNs:0} ns.";
        ctx.Ok(msg);
        return ActionResult.Ok(msg) with { Data = r };
    }

    /// <summary>
    /// Vérifie un lecteur choisi pour le test d'écriture. Renvoie le dossier de test, ou un message de refus.
    /// Le lecteur doit être un volume local prêt (disque fixe ou amovible), pas un partage réseau ni un lecteur optique.
    /// </summary>
    public static (string? Folder, string? Refusal) BenchFolder(string? drive, string tempDir)
    {
        if (string.IsNullOrWhiteSpace(drive)) return (Path.Combine(tempDir, "AtelierPC_test"), null);
        var letter = drive.Trim().TrimEnd('\\', ':');
        if (letter.Length != 1 || !char.IsAsciiLetter(letter[0])) return (null, $"Lecteur « {drive} » non valide.");
        try
        {
            var info = new DriveInfo(letter + ":\\");
            if (!info.IsReady) return (null, $"Le lecteur {letter}: n'est pas prêt.");
            if (info.DriveType is not (DriveType.Fixed or DriveType.Removable)) return (null, $"Le lecteur {letter}: n'est pas un disque local (type {info.DriveType}).");
            return (Path.Combine(info.RootDirectory.FullName, "AtelierPC_test"), null);
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return (null, $"Lecteur {letter}: inaccessible : {ex.Message}");
        }
    }

    public static async Task<ActionResult> RunDisk(ActionContext ctx)
    {
        var drive = ctx.Inputs.BenchDrive;
        var (dir, refusal) = BenchFolder(drive, ctx.Tools.TempDir);
        if (dir is null) return ActionResult.Failed(refusal!);
        string label = string.IsNullOrWhiteSpace(drive) ? "disque système" : $"lecteur {drive.Trim().TrimEnd('\\')}";

        // Santé et protection du disque visé avant toute écriture.
        var disks = await Actions.RecoveryActions.ReadDisks(ctx).ConfigureAwait(false);
        var letter = string.IsNullOrWhiteSpace(drive) ? Path.GetPathRoot(ctx.Tools.TempDir)?.TrimEnd('\\') : drive.Trim().TrimEnd('\\');
        var target = disks.FirstOrDefault(d => (d.Letters ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(l => l.Equals(letter, StringComparison.OrdinalIgnoreCase)))
                     ?? (string.IsNullOrWhiteSpace(drive) ? disks.FirstOrDefault(d => d.IsProtectedSystemDisk) : null);
        if (target is { IsReadOnly: true } or { IsOffline: true })
            return ActionResult.Failed($"Le disque {target.Number} est protégé en écriture ou hors ligne (mode labo ?) : test refusé.");
        if (SmartService.FindSmartctl(ctx.Paths) is not null)
        {
            ctx.Step($"Vérification de la santé du {label}");
            var health = (await DiskActions.ReadHealth(ctx, disks).ConfigureAwait(false))
                .FirstOrDefault(e => target is not null ? e.Disk?.Number == target.Number : e.Disk?.IsProtectedSystemDisk == true);
            if (health?.Evaluation.Health == DiskHealth.Mauvais)
                return ActionResult.Failed($"Le {label} est en mauvais état : test refusé (il écrit 1 Go). Sauvegardez d'abord les données.");
            if (health?.Evaluation.Health == DiskHealth.Prudence && target is { IsProtectedSystemDisk: false })
                return ActionResult.Failed($"Le {label} est à surveiller (SMART) : test d'écriture refusé pour préserver les données. Utilisez l'analyse de surface en lecture seule.");
        }
        else ctx.Warn("smartctl absent : santé du disque non vérifiée avant le test.");
        if (ctx.Simulation)
        {
            ctx.MarkSimulated();
            return ActionResult.Ok("Test du disque : simulé (il écrit un fichier temporaire).");
        }

        ctx.Step($"Test du {label} (fichier temporaire de {DiskTestMiB} Mo)", 0);
        DiskBenchResult r;
        try
        {
            r = await Task.Run(() => DiskBench.Run(dir, DiskTestMiB, TimeSpan.FromSeconds(5), ProgressFor(ctx), ctx.Token)).ConfigureAwait(false);
        }
        catch (IOException ex)
        {
            return ActionResult.Failed($"Test du disque impossible : {ex.Message}");
        }
        finally
        {
            try { if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        new BenchStore(ctx.Paths).Update(ctx.MachineName, b => b.Disk = r);
        var msg = $"{char.ToUpperInvariant(label[0])}{label[1..]} : lecture {r.SeqReadMBps:N0} Mo/s, écriture {r.SeqWriteMBps:N0} Mo/s · 4 Ko aléatoire : {r.Random4kReadIops:N0} IOPS en lecture ({r.Random4kReadIopsQd32:N0} à 32 requêtes), {r.Random4kWriteIops:N0} en écriture.";
        ctx.Ok(msg);
        return ActionResult.Ok(msg) with { Data = r };
    }
}
