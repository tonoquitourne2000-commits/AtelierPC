using AtelierPC.Core.Actions;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Config;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Info;
using AtelierPC.Core.Model;
using AtelierPC.Core.Reports;

namespace AtelierPC.Core.Tests;

/// <summary>Registre simulé derrière reg.exe (query / add / delete), pour les réglages de confort.</summary>
public sealed class FakeRegistry
{
    public Dictionary<(string Key, string Name), (string Type, string Value)> Values { get; } = new();

    public void Attach(FakeProcessRunner runner) => runner.On(s => FakeProcessRunner.IsTool(s, "reg.exe"), Reply);

    public uint? Dword(string key, string name) =>
        Values.TryGetValue((key, name), out var v) && v.Type == "REG_DWORD" ? Convert.ToUInt32(v.Value, 16) : null;

    private ProcessOutcome Reply(ProcessSpec s)
    {
        var a = s.Arguments.ToArray();
        string key = a[1];
        int vi = Array.IndexOf(a, "/v");
        string? name = vi >= 0 ? a[vi + 1] : null;
        switch (a[0])
        {
            case "query" when name is not null:
                return Values.TryGetValue((key, name), out var v)
                    ? new ProcessOutcome(0, [key, $"    {name}    {v.Type}    {v.Value}"])
                    : new ProcessOutcome(1, []);
            case "add" when name is not null:
                var type = a[Array.IndexOf(a, "/t") + 1];
                var data = a[Array.IndexOf(a, "/d") + 1];
                Values[(key, name)] = (type, type == "REG_DWORD" ? "0x" + uint.Parse(data).ToString("x") : data);
                return new ProcessOutcome(0, []);
            case "delete" when name is not null:
                Values.Remove((key, name));
                return new ProcessOutcome(0, []);
            default:
                return new ProcessOutcome(0, []);
        }
    }
}

public static class ComfortTweakTests
{
    private static ComfortTweak Tweak(string id) => ComfortTweaks.All.First(t => t.Id == id);

    public static async Task ThisPc_AppliesAndShowsState()
    {
        using var env = new TestEnv();
        var reg = new FakeRegistry();
        reg.Attach(env.Processes);
        var t = Tweak(ComfortTweaks.ThisPcId);
        var ctx = env.Context();

        Assert.Equal(t.DefaultState, await ComfortTweaks.ReadState(ctx, t));
        var r = await ComfortTweaks.Apply(ctx, t);
        Assert.Equal(ActionStatus.Reussi, r.Status, r.Message);
        Assert.Equal(0u, reg.Dword(ComfortTweaks.HideIconsKey, "{20D04FE0-3AEA-1069-A2D8-08002B30309D}"));
        Assert.Equal(t.AppliedState, await ComfortTweaks.ReadState(ctx, t));
    }

    public static async Task Restore_PutsBackOriginalValue_NotWindowsDefault()
    {
        using var env = new TestEnv();
        var reg = new FakeRegistry();
        reg.Attach(env.Processes);
        // Le client avait masqué les extensions ET les fichiers cachés affichés : valeurs d'origine à retrouver.
        reg.Values[(ComfortTweaks.AdvancedKey, "HideFileExt")] = ("REG_DWORD", "0x1");
        var t = Tweak("explorateur-extensions");
        var ctx = env.Context();

        await ComfortTweaks.Apply(ctx, t);
        Assert.Equal(0u, reg.Dword(ComfortTweaks.AdvancedKey, "HideFileExt"));
        // Seconde application : la sauvegarde d'origine ne doit pas être écrasée.
        await ComfortTweaks.Apply(ctx, t);
        var r = await ComfortTweaks.Restore(ctx, t);
        Assert.Equal(ActionStatus.Reussi, r.Status, r.Message);
        Assert.Equal(1u, reg.Dword(ComfortTweaks.AdvancedKey, "HideFileExt"));
        Assert.Contains("origine", r.Message);
    }

    public static async Task Restore_DeletesValueThatDidNotExist()
    {
        using var env = new TestEnv();
        var reg = new FakeRegistry();
        reg.Attach(env.Processes);
        var t = Tweak(ComfortTweaks.ThisPcId);
        var ctx = env.Context();
        await ComfortTweaks.Apply(ctx, t);
        await ComfortTweaks.Restore(ctx, t);
        Assert.Null(reg.Dword(ComfortTweaks.HideIconsKey, "{20D04FE0-3AEA-1069-A2D8-08002B30309D}"));
    }

    public static async Task RestoreAll_RestoresEveryChangedTweak()
    {
        using var env = new TestEnv();
        var reg = new FakeRegistry();
        reg.Attach(env.Processes);
        var ctx = env.Context();
        await ComfortTweaks.Apply(ctx, Tweak(ComfortTweaks.ThisPcId));
        await ComfortTweaks.Apply(ctx, Tweak("explorateur-caches"));
        var r = await ComfortTweaks.RestoreAll(ctx);
        Assert.Equal(ActionStatus.Reussi, r.Status, r.Message);
        Assert.Equal(0, ComfortTweaks.LoadSnapshot(env.Paths, "PC-TEST").Tweaks.Count);
        Assert.Null(reg.Dword(ComfortTweaks.HideIconsKey, "{20D04FE0-3AEA-1069-A2D8-08002B30309D}"));
    }

    public static void EveryTweak_HasRestoreAndFrenchLabels()
    {
        Assert.True(ComfortTweaks.All.Select(t => t.Id).Distinct().Count() == ComfortTweaks.All.Count, "Identifiants en double.");
        foreach (var t in ComfortTweaks.All)
        {
            Assert.True(t.Values.Count > 0, t.Id);
            Assert.False(string.IsNullOrWhiteSpace(t.AppliedState) || string.IsNullOrWhiteSpace(t.DefaultState), t.Id);
        }
        var defs = ComfortTweaks.Create().ToList();
        Assert.True(defs.Any(d => d.Id == ComfortTweaks.RestoreAllId), "Carte « Tout restaurer » absente.");
        Assert.True(defs.Where(d => d.Id != ComfortTweaks.RestoreAllId).All(d => d.Undo is not null && d.ReadState is not null), "Chaque réglage doit avoir un retour et un état.");
    }
}

public static class SoftwareCatalogTests
{
    public static void Builtin_IsValidAndHasPromptExamples()
    {
        var ids = SoftwareCatalog.Builtin.Select(e => e.WingetId).ToList();
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count(), "Identifiants en double");
        Assert.True(SoftwareCatalog.Builtin.All(e => SoftwareCatalog.IsUsable(e.WingetId) && e.Description.Length > 5));
        foreach (var id in new[] { "Mozilla.Firefox.fr", "Google.Chrome", "VideoLAN.VLC", "7zip.7zip", "RARLab.WinRAR", "Valve.Steam", "Discord.Discord", "OBSProject.OBSStudio", "Microsoft.VisualStudioCode", "TheDocumentFoundation.LibreOffice", "Mozilla.Thunderbird.fr" })
            Assert.True(ids.Contains(id), $"{id} absent du catalogue.");
    }

    public static void Merge_AddsCustomOnce_AndRejectsOptionLikeIds()
    {
        var entries = new[]
        {
            new CatalogEntry { Name = "VLC", WingetId = "VideoLAN.VLC", Category = "Multimédia" },
            new CatalogEntry { Name = "Piège", WingetId = "--override", Category = "Divers" },
            new CatalogEntry { Name = "Doublon", WingetId = "videolan.vlc", Category = "Divers" },
        };
        var custom = new[] { new SoftwareItem { Name = "VLC perso", WingetId = "VideoLAN.VLC" }, new SoftwareItem { Name = "Outil maison", WingetId = "Atelier.Outil" } };
        var list = SoftwareCatalog.Merge(entries, custom);
        Assert.Equal(2, list.Count);
        Assert.Equal(SoftwareCatalog.CustomCategory, list[0].Category);
        Assert.Equal("Outil maison", list[0].Name);
        Assert.False(list.Any(e => e.WingetId.StartsWith('-')));
    }

    public static void Load_FallsBackToBuiltinOnBadFile()
    {
        using var env = new TestEnv();
        Directory.CreateDirectory(env.Paths.ConfigDir);
        File.WriteAllText(Path.Combine(env.Paths.ConfigDir, SoftwareCatalog.FileName), "{ pas du json");
        var list = SoftwareCatalog.Load(env.Paths.ConfigDir, [], out var warning);
        Assert.Equal(SoftwareCatalog.Builtin.Count, list.Count);
        Assert.NotNull(warning);
    }

    public static void PackagedCatalogue_MatchesBuiltin()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "package", "config", "catalogue.json"))) root = Path.GetDirectoryName(root);
        Assert.NotNull(root, "package/config/catalogue.json introuvable.");
        var list = SoftwareCatalog.Load(Path.Combine(root!, "package", "config"), [], out var warning);
        Assert.Null(warning);
        Assert.Equal(SoftwareCatalog.Builtin.Count, list.Count);
    }

    public static void Monogram_IsTwoLetters()
    {
        Assert.Equal("VM", new CatalogEntry { Name = "VLC media player" }.Monogram);
        Assert.Equal("7Z", new CatalogEntry { Name = "7-Zip" }.Monogram);
        Assert.Equal("St", new CatalogEntry { Name = "Steam" }.Monogram);
    }
}

public static class TestReportTests
{
    private static ReportInputs Inputs(BenchResults bench, DiskHealthSummary? smart = null) => new()
    {
        Machine = "PC-TEST",
        Technician = "Testeur",
        Bench = bench,
        Smart = smart,
        System = new SystemSnapshot { CpuName = "Processeur <test>", RamGb = 16 },
        Brand = new BrandSettings { Company = "Atelier & Co", Tagline = "Activité", Contact = "06 00 00 00 00" },
        Now = new DateTime(2026, 12, 14, 9, 0, 0),
    };

    public static void Empty_IsNotTested_NeverInvented()
    {
        var r = TestReport.Build(ReportScope.Complet, Inputs(new BenchResults()));
        Assert.Equal(4, r.Sections.Count);
        Assert.True(r.Sections.All(s => s.Verdict == "Non testé"));
        Assert.Equal(CheckStatus.Info, r.Status);
        Assert.Contains("Aucun test", r.Verdict);
    }

    public static void RamBandwidth_IsNotAnErrorTest()
    {
        var b = new BenchResults { Ram = new RamBenchResult { Date = DateTime.Now, CopyGBps = 20, LatencyNs = 80 } };
        var s = TestReport.Build(ReportScope.Memoire, Inputs(b)).Sections.Single();
        Assert.Contains("Aucune recherche d'erreurs", s.Note ?? "");
        Assert.Contains("stabilité non testée", s.Verdict);
    }

    public static void MemoryErrors_AreAProblemAndAnAnomaly()
    {
        var b = new BenchResults { RamStability = new StabilityResult { Date = DateTime.Now, Minutes = 10, Status = "Echec", Errors = 3, Load = 100, Limit = 85 } };
        var r = TestReport.Build(ReportScope.Complet, Inputs(b));
        Assert.Equal(CheckStatus.Probleme, r.Status);
        Assert.True(r.Anomalies.Any(a => a.Category == "Mémoire vive" && a.Status == CheckStatus.Probleme));
        Assert.Contains("3 erreur(s)", r.Sections.First(s => s.Title == "Mémoire vive").Verdict);
    }

    public static void Smart_Caution_IsReported()
    {
        var smart = new DiskHealthSummary { Date = DateTime.Now, Disks = [new DiskHealthLine { Number = 1, Model = "HDD", Media = "Disque dur", Health = DiskHealth.Prudence, Reasons = ["12 secteurs réalloués."] }] };
        var r = TestReport.Build(ReportScope.Stockage, Inputs(new BenchResults(), smart));
        Assert.Equal(CheckStatus.Attention, r.Status);
        Assert.Contains("12 secteurs réalloués.", string.Join(" ", r.Sections[0].Rows.SelectMany(x => x.Cells)));
    }

    public static void Html_IsEscaped_AndUsesBrandSettings()
    {
        var b = new BenchResults { Cpu = new CpuBenchResult { Date = DateTime.Now, SingleThread = 1000, MultiThread = 8000, Threads = 8 } };
        var html = TestReport.Build(ReportScope.Complet, Inputs(b)).ToHtml();
        Assert.Contains("Atelier &amp; Co", html);
        Assert.Contains("06 00 00 00 00", html);
        Assert.Contains("Processeur &lt;test&gt;", html);
        Assert.DoesNotContain("<test>", html);
        Assert.Contains("Synthèse par composant", html);
        Assert.Contains("</html>", html);
        Assert.DoesNotContain("17 28 33", html); // plus aucune coordonnée codée en dur
    }

    public static void SessionReport_UsesBrandFromSettings()
    {
        var r = new SessionReport(DateTime.Now, "", "", "T", "PC", null, null, null, null, "", false, false, []) { Company = "Mon atelier", BrandLines = "Ligne" };
        var html = r.Render(".html");
        Assert.Contains("Mon atelier", html);
        Assert.DoesNotContain("FH Informatique", html);
    }
}

public static class V3BenchTests
{
    public static void MemoryAmount_KeepsWindowsReserve()
    {
        Assert.Equal(4096, Stability.MemoryMiB(16384, "25 %"));
        Assert.Equal(4096, Stability.MemoryMiB(16384, "4096"));
        Assert.Equal(14335 - 0, Math.Min(Stability.MemoryMiB(16384, "Maximum"), 14335));
        Assert.Throws<ArgumentException>(() => Stability.MemoryMiB(16384, "20000"));
        Assert.Throws<ArgumentException>(() => Stability.MemoryMiB(1024, "50 %"));
        Assert.Throws<ArgumentException>(() => Stability.MemoryMiB(16384, "abc"));
    }

    public static void ThermalGuard_IgnoresMarginSensors_AndReducesLoad()
    {
        Assert.False(ThermalGuard.Absolute("Core Distance to TjMax"));
        Assert.False(ThermalGuard.Absolute("Marge avant TjMax"));
        Assert.True(ThermalGuard.Absolute("CPU Package"));
        Assert.Equal(0, ThermalGuard.Adjust(100, 100, 90, 90));
        Assert.Equal(50, ThermalGuard.Adjust(100, 100, 86, 90));
        Assert.Equal(55, ThermalGuard.Adjust(50, 100, 60, 90));
    }

    public static void ThermalGuard_IntegratedGraphics()
    {
        Assert.True(ThermalGuard.IsIntegrated("Intel(R) Iris(R) Xe Graphics"));
        Assert.True(ThermalGuard.IsIntegrated("AMD Radeon(TM) Graphics"));
        Assert.False(ThermalGuard.IsIntegrated("AMD Radeon RX 7800 XT"));
        Assert.False(ThermalGuard.IsIntegrated("NVIDIA GeForce RTX 4060"));
        Assert.True(ThermalGuard.SharedPackage("Intel(R) UHD Graphics 770", "Intel(R) Core(TM) i5-12400", "CPU Package"));
        Assert.False(ThermalGuard.SharedPackage("Intel(R) UHD Graphics 770", "AMD Ryzen 5", "CPU Package"));
    }

    public static void BenchFolder_DefaultIsTemp_AndRejectsBadDrive()
    {
        var (folder, refusal) = BenchActions.BenchFolder(null, "/tmp/x");
        Assert.Equal(Path.Combine("/tmp/x", "AtelierPC_test"), folder);
        Assert.Null(refusal);
        var bad = BenchActions.BenchFolder("../etc", "/tmp/x");
        Assert.Null(bad.Folder);
        Assert.NotNull(bad.Refusal);
    }

    public static void DriveTrend_FlagsNewReallocatedSectors()
    {
        var t0 = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var a = new DrivePoint(t0, DiskHealth.Bon, 35, 100, 1.0, 1000, null, 0, 0, 0, 0, null);
        var b = a with { Date = t0.AddDays(1), Hours = 1010, Reallocated = 8, Uncorrectable = 1 };
        var (text, alert) = DriveTrend.Compare(a, b);
        Assert.True(alert);
        Assert.Contains("Réallocations +8", text);
        Assert.Contains("Secteurs incorrigibles +1", text);
        var (_, suspicious) = DriveTrend.Compare(b, a);
        Assert.True(suspicious, "Chronologie inversée non signalée.");
    }
}

public static class CancellationTests
{
    private static ActionDefinition TwoCommands(bool uninterruptible, CancellationTokenSource stopAfterFirst) => new()
    {
        Id = "essai-arret",
        Title = "Essai d'arrêt",
        Description = "Deux commandes",
        Page = AppPage.Maintenance,
        Risk = RiskLevel.ModifieLeSysteme,
        Uninterruptible = uninterruptible,
        Run = async ctx =>
        {
            await ctx.Exec(new ProcessSpec("cmd1.exe", []));
            stopAfterFirst.Cancel(); // le technicien clique « Annuler » pendant la première commande
            await ctx.Exec(new ProcessSpec("cmd2.exe", []));
            return ActionResult.Ok("Terminé");
        },
    };

    public static async Task StopAfterStep_FinishesCurrentCommand_ThenStops()
    {
        using var env = new TestEnv();
        using var stop = new CancellationTokenSource();
        var r = await env.Runner().RunAsync(TwoCommands(false, stop), false, null, null, CancellationToken.None, stop.Token);
        Assert.Equal(ActionStatus.Annule, r.Status, r.Message);
        Assert.Equal(1, env.Processes.CallsTo("cmd1.exe").Count());
        Assert.Equal(0, env.Processes.CallsTo("cmd2.exe").Count());
    }

    public static async Task Uninterruptible_IgnoresStopRequest()
    {
        using var env = new TestEnv();
        using var stop = new CancellationTokenSource();
        var r = await env.Runner().RunAsync(TwoCommands(true, stop), false, null, null, CancellationToken.None, stop.Token);
        Assert.Equal(ActionStatus.Reussi, r.Status, r.Message);
        Assert.Equal(1, env.Processes.CallsTo("cmd2.exe").Count());
    }

    public static void LabMode_IsUninterruptible()
    {
        var all = ActionCatalog.CreateAll();
        foreach (var id in new[] { ActionIds.LabModeOn, ActionIds.LabModeOff, ActionIds.DiskOffline, ActionIds.DiskReadOnlyOnline, ActionIds.DiskClearReadOnly })
            Assert.True(all.Single(a => a.Id == id).Uninterruptible, id);
    }
}
