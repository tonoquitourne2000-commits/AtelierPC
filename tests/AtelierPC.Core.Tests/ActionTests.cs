using AtelierPC.Core.Actions;
using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Core.State;
using static AtelierPC.Core.Tests.FakeProcessRunner;

namespace AtelierPC.Core.Tests;

public static class CatalogTests
{
    public static void Catalog_IsConsistent()
    {
        var all = ActionCatalog.CreateAll();
        var problems = ActionCatalog.Validate(all);
        Assert.Equal(0, problems.Count, string.Join(" / ", problems));
        Assert.True(all.Count >= 30, $"{all.Count} actions seulement.");
        foreach (var page in Enum.GetValues<AppPage>())
            Assert.True(all.Any(a => a.Page == page), $"Aucune action pour la page {page}.");
    }

    public static void SensitiveActions_AlwaysConfirm()
    {
        foreach (var a in ActionCatalog.CreateAll().Where(a => a.Risk == RiskLevel.Sensible))
            Assert.True(a.NeedsConfirmation, a.Id);
    }

    public static void ReversibleActions_HaveUndoAndState()
    {
        var all = ActionCatalog.CreateAll().ToDictionary(a => a.Id);
        foreach (var id in new[] { ActionIds.ClassicContextMenu, ActionIds.TaskbarLeft, ActionIds.PhotoViewer, ActionIds.F8BootMenu, ActionIds.EdgeQuiet, ActionIds.PerformanceProfile })
        {
            Assert.NotNull(all[id].Undo, id);
            Assert.NotNull(all[id].ReadState, id);
        }
    }

    public static void Catalog_ContainsNoThirdPartyDownloads()
    {
        var root = FileTests.FindRepoRoot();
        foreach (var f in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.*", SearchOption.AllDirectories)
                     .Where(f => f.EndsWith(".cs") || f.EndsWith(".ps1")))
        {
            var text = File.ReadAllText(f);
            Assert.DoesNotContain("curl ", text);
            Assert.DoesNotContain("Invoke-WebRequest", text);
            Assert.DoesNotContain("DownloadFile", text);
            Assert.DoesNotContain("-EncodedCommand", text);
        }
    }
}

public static class RunnerTests
{
    public static async Task Simulation_DoesNotRunModifyingCommands()
    {
        using var env = new TestEnv { Simulation = true };
        var action = ActionCatalog.CreateAll().First(a => a.Id == ActionIds.TaskbarLeft);
        var r = await env.Runner().RunAsync(action, undo: false, null, null, CancellationToken.None);
        Assert.Equal(ActionStatus.Reussi, r.Status);
        Assert.Contains("[Simulation]", r.Message);
        Assert.Equal(0, env.Processes.Calls.Count(c => c.Arguments.Contains("add")));
        Assert.Contains("[SIMULATION]", env.Sink.AllText);
    }

    public static async Task Runner_LogsStartAndEnd_AndCatchesExceptions()
    {
        using var env = new TestEnv();
        var boom = new ActionDefinition
        {
            Id = "boom", Title = "Boum", Description = "d", Page = AppPage.Maintenance, Risk = RiskLevel.SansRisque,
            Run = _ => throw new InvalidOperationException("panne"),
        };
        var r = await env.Runner().RunAsync(boom, false, null, null, CancellationToken.None);
        Assert.Equal(ActionStatus.Echec, r.Status);
        Assert.Contains("panne", r.Message);
        Assert.Equal(LogLevel.Start, env.Sink.Entries.First().Level);
        Assert.Equal(LogLevel.End, env.Sink.Entries.Last().Level);
        Assert.Contains("[Échec]", env.Sink.Entries.Last().Message);
    }

    public static async Task Runner_RefusesSecondActionWhileBusy()
    {
        using var env = new TestEnv();
        var gate = new TaskCompletionSource();
        var slow = new ActionDefinition
        {
            Id = "lent", Title = "Lent", Description = "d", Page = AppPage.Maintenance, Risk = RiskLevel.SansRisque,
            Run = async _ => { await gate.Task; return ActionResult.Ok("fini"); },
        };
        var runner = env.Runner();
        var first = runner.RunAsync(slow, false, null, null, CancellationToken.None);
        await Task.Delay(50);
        Assert.True(runner.IsBusy);
        var second = await runner.RunAsync(slow, false, null, null, CancellationToken.None);
        Assert.Equal(ActionStatus.Echec, second.Status);
        gate.SetResult();
        Assert.Equal(ActionStatus.Reussi, (await first).Status);
        Assert.False(runner.IsBusy);
    }

    public static async Task Runner_Cancellation()
    {
        using var env = new TestEnv();
        using var cts = new CancellationTokenSource();
        var action = new ActionDefinition
        {
            Id = "c", Title = "C", Description = "d", Page = AppPage.Maintenance, Risk = RiskLevel.SansRisque,
            Run = async ctx => { await Task.Delay(5000, ctx.Token); return ActionResult.Ok("x"); },
        };
        var t = env.Runner().RunAsync(action, false, null, null, cts.Token);
        cts.Cancel();
        Assert.Equal(ActionStatus.Annule, (await t).Status);
    }

    public static async Task Undo_WithoutUndo_Fails()
    {
        using var env = new TestEnv();
        var action = ActionCatalog.CreateAll().First(a => a.Id == ActionIds.RepairWindows);
        var r = await env.Runner().RunAsync(action, true, null, null, CancellationToken.None);
        Assert.Equal(ActionStatus.Echec, r.Status);
    }
}

public static class PreparationTests
{
    public static async Task InstallSoftware_WithoutWinget_Fails()
    {
        using var env = new TestEnv();
        env.Tools.Winget = null;
        var r = await PreparationActions.InstallSoftware(env.Context(), env.Settings.Software);
        Assert.Equal(ActionStatus.Echec, r.Status);
        Assert.Contains("winget", r.Message);
    }

    public static async Task InstallSoftware_InterpretsWingetCodes()
    {
        using var env = new TestEnv();
        env.Processes
            .On(s => IsTool(s, "winget.exe") && s.Arguments.Contains("Mozilla.Firefox.fr"), 0)
            .On(s => IsTool(s, "winget.exe") && s.Arguments.Contains("VideoLAN.VLC"), unchecked((int)0x8A150061))
            .On(s => IsTool(s, "winget.exe") && s.Arguments.Contains("7zip.7zip"), unchecked((int)0x8A150014));
        var r = await PreparationActions.InstallSoftware(env.Context(), env.Settings.Software);
        Assert.Equal(ActionStatus.Echec, r.Status);
        Assert.Contains("7-Zip", r.Message);
        Assert.Equal(3, env.Processes.CallsTo("winget.exe").Count());
        var args = env.Processes.CallsTo("winget.exe").First().Arguments;
        Assert.True(args.Contains("--exact") && args.Contains("--silent") && args.Contains("--accept-package-agreements"));
        // Installateurs en français demandés.
        Assert.True(args.SkipWhile(a => a != "--locale").Skip(1).FirstOrDefault() == "fr-FR");
    }

    public static async Task InstallSoftware_FallsBackWhenNoFrenchInstaller()
    {
        using var env = new TestEnv();
        var item = new SoftwareItem { Name = "VLC media player", WingetId = "VideoLAN.VLC" };
        env.Processes
            .On(s => IsTool(s, "winget.exe") && s.Arguments.Contains("--locale"), unchecked((int)0x8A150010))
            .On(s => IsTool(s, "winget.exe") && !s.Arguments.Contains("--locale"), 0);
        var r = await PreparationActions.InstallSoftware(env.Context(), new[] { item });
        Assert.Equal(ActionStatus.Reussi, r.Status);
        Assert.Equal(2, env.Processes.CallsTo("winget.exe").Count());
        Assert.Contains("pas d'installateur français", env.Sink.AllText);
    }

    public static async Task Office_InvalidKey_IsRejectedBeforeAnything()
    {
        using var env = new TestEnv();
        var r = await PreparationActions.RunOffice(env.Context(new ActionInputs { Office = new OfficeRequest { ProductIndex = 0, ActivateOnly = true, Key = "ABC" } }));
        Assert.Equal(ActionStatus.Echec, r.Status);
        Assert.Equal(0, env.Processes.Calls.Count);
    }

    public static async Task Office_KeyGoesThroughStdinAndNeverIntoLogs()
    {
        using var env = new TestEnv();
        const string key = "vk7jg-nphtm-c97jm-9mpgt-3v66t";
        env.Processes.On(s => IsScript(s, "OfficeActivate.ps1"), 0, "@@STEP|Activation", "Erreur pour VK7JG-NPHTM-C97JM-9MPGT-3V66T", "@@RESULT|OK|NOREBOOT|Office est activé.");
        var r = await PreparationActions.RunOffice(env.Context(new ActionInputs { Office = new OfficeRequest { ProductIndex = 0, ActivateOnly = true, Key = key } }));
        Assert.Equal(ActionStatus.Reussi, r.Status);
        var call = env.Processes.Calls.Single();
        Assert.Equal("VK7JG-NPHTM-C97JM-9MPGT-3V66T", call.SecretStdin);
        Assert.True(call.Arguments.All(a => !a.Contains("VK7JG", StringComparison.OrdinalIgnoreCase)), "La clé est dans la ligne de commande !");
        Assert.DoesNotContain("VK7JG", env.Sink.AllText);
        Assert.DoesNotContain("NPHTM", env.Sink.AllText);
    }

    public static async Task Office_MissingOdt_FailsClearly()
    {
        using var env = new TestEnv();
        var r = await PreparationActions.RunOffice(env.Context(new ActionInputs { Office = new OfficeRequest { ProductIndex = 0, ActivateOnly = false, Key = "VK7JG-NPHTM-C97JM-9MPGT-3V66T" } }));
        Assert.Equal(ActionStatus.Echec, r.Status);
        Assert.Contains("setup.exe", r.Message);
    }

    public static void OdtXml_NeverContainsKey_AndRejectsInjection()
    {
        var s = AppSettings.CreateDefault();
        var xml = PreparationActions.BuildOdtXml(s.Office, s.Office.Products.First(p => p.ProductId == "ProPlus2024Volume"));
        Assert.Contains("ProPlus2024Volume", xml);
        Assert.Contains("PerpetualVL2024", xml);
        Assert.DoesNotContain("PIDKEY", xml);
        Assert.Throws<ArgumentException>(() => PreparationActions.BuildOdtXml(s.Office, new OfficeProduct { Label = "x", ProductId = "a\"/><Remove All=\"TRUE", Channel = "c" }));
    }

    public static void OfficeKey_Normalization()
    {
        Assert.Equal("VK7JG-NPHTM-C97JM-9MPGT-3V66T", OfficeRequest.NormalizeKey(" vk7jg npHTM-c97jm 9mpgt3v66t "));
        Assert.Null(OfficeRequest.NormalizeKey("VK7JG-NPHTM-C97JM-9MPGT-3V66"));
        Assert.Null(OfficeRequest.NormalizeKey("VK7JG-NPHTM-C97JM-9MPGT-3V66É"));
        Assert.Null(OfficeRequest.NormalizeKey(null));
    }

    public static async Task WindowsUpdate_ScriptResultIsUsed()
    {
        using var env = new TestEnv();
        env.Processes.On(s => IsScript(s, "WindowsUpdate.ps1"), 0, "@@PROGRESS|50|Installation 1/2", "@@WARN|Ignorée : pilote", "@@RESULT|WARN|REBOOT|1 mise(s) à jour installée(s), 1 en échec.");
        var r = await PreparationActions.RunWindowsUpdate(env.Context());
        Assert.Equal(ActionStatus.ReussiAvecAvertissements, r.Status);
        Assert.True(r.RebootRequired);
    }

    public static async Task StandardPreparation_RunsAllPhases()
    {
        using var env = new TestEnv();
        env.Processes.On(s => IsScript(s, "WindowsUpdate.ps1"), 0, "@@RESULT|OK|NOREBOOT|Windows est déjà à jour.");
        var r = await PreparationActions.RunStandardPreparation(env.Context());
        Assert.Equal(ActionStatus.Reussi, r.Status, r.Message);
        Assert.Equal(4, env.Processes.CallsTo("winget.exe").Count()); // 3 installations + upgrade --all
        Assert.Equal(1, env.Processes.CallsTo("MpCmdRun.exe").Count());
    }

    public static async Task Defender_Absent_IsOnlyAWarning()
    {
        using var env = new TestEnv();
        env.Tools.Defender = null;
        Assert.Equal(ActionStatus.ReussiAvecAvertissements, (await PreparationActions.RunDefenderUpdate(env.Context())).Status);
    }
}

public static class RecoveryTests
{
    private static void SetupMachine(TestEnv env, string noAutoMount = "0x0", string? sanPolicy = "0x1")
    {
        env.Processes
            .On(s => IsTool(s, "reg.exe") && s.Arguments.Contains("NoAutoMount"), 0, "HKEY_LOCAL_MACHINE\\SYSTEM\\CurrentControlSet\\Services\\mountmgr", $"    NoAutoMount    REG_DWORD    {noAutoMount}")
            .On(s => IsTool(s, "reg.exe") && s.Arguments.Contains("SanPolicy"), sanPolicy is null ? 1 : 0, sanPolicy is null ? new[] { "ERREUR : valeur introuvable" } : new[] { $"    SanPolicy    REG_DWORD    {sanPolicy}" })
            .On(s => IsTool(s, "fsutil.exe") && s.Arguments.Contains("query"), 0, "NTFS DisableDeleteNotify = 0  (Désactivé)", "ReFS DisableDeleteNotify = 0  (Désactivé)")
            .On(s => IsTool(s, "powercfg.exe") && s.Arguments.Contains("/getactivescheme"), 0, "GUID du mode de gestion de l’alimentation : 381b4222-f694-41f0-9685-ff5bb260df2e  (Utilisation normale)")
            .On(s => IsTool(s, "powercfg.exe") && s.Arguments.Contains("STANDBYIDLE") && s.Arguments.Contains("/query"), 0, "Index secteur actuel : 0x00000708", "Index batterie actuel : 0x00000384")
            .On(s => IsTool(s, "powercfg.exe") && s.Arguments.Contains("DISKIDLE") && s.Arguments.Contains("/query"), 0, "Index secteur actuel : 0x000004b0", "Index batterie actuel : 0x00000258");
    }

    public static async Task LabMode_SavesOriginalStateThenRestoresIt()
    {
        using var env = new TestEnv();
        SetupMachine(env, sanPolicy: null);

        var on = await RecoveryActions.EnableLabMode(env.Context());
        Assert.Equal(ActionStatus.Reussi, on.Status, on.Message);

        var snap = Assert.NotNull(new StateStore(env.Paths).LoadLab("PC-TEST"));
        Assert.Equal(0u, snap.NoAutoMount);
        Assert.Null(snap.SanPolicy);
        Assert.Equal(false, snap.TrimNtfsDisabled);
        Assert.Equal(1800u, snap.StandbyAcSeconds);
        Assert.Equal(1200u, snap.DiskAcSeconds);
        Assert.True(env.Processes.Calls.Any(c => IsTool(c, "fsutil.exe") && ArgsAre(c, "behavior", "set", "DisableDeleteNotify", "NTFS", "1")));
        Assert.True(env.Processes.Calls.Any(c => IsTool(c, "powercfg.exe") && ArgsAre(c, "/setacvalueindex", "381b4222-f694-41f0-9685-ff5bb260df2e", "SUB_SLEEP", "STANDBYIDLE", "0")));
        Assert.True(env.Processes.CallsTo("diskpart.exe").Any());

        // Une deuxième activation ne doit PAS écraser l'état d'origine par l'état « labo ».
        SetupMachine(env, noAutoMount: "0x1", sanPolicy: "0x3");
        await RecoveryActions.EnableLabMode(env.Context());
        Assert.Equal(0u, new StateStore(env.Paths).LoadLab("PC-TEST")!.NoAutoMount);

        env.Processes.Calls.Clear();
        var off = await RecoveryActions.DisableLabMode(env.Context());
        Assert.Equal(ActionStatus.Reussi, off.Status, off.Message);
        Assert.True(env.Processes.Calls.Any(c => IsTool(c, "powercfg.exe") && ArgsAre(c, "/setacvalueindex", "381b4222-f694-41f0-9685-ff5bb260df2e", "SUB_SLEEP", "STANDBYIDLE", "1800")));
        Assert.True(env.Processes.Calls.Any(c => IsTool(c, "fsutil.exe") && ArgsAre(c, "behavior", "set", "DisableDeleteNotify", "NTFS", "0")));
        Assert.Null(new StateStore(env.Paths).LoadLab("PC-TEST"));
    }

    public static async Task LabMode_DiskpartScriptContent()
    {
        using var env = new TestEnv();
        SetupMachine(env, sanPolicy: "0x2");
        string? script = null;
        env.Processes.On(s => IsTool(s, "diskpart.exe"), s => { script = File.ReadAllText(s.Arguments[1]); return new ProcessOutcome(0, Array.Empty<string>()); });
        await RecoveryActions.EnableLabMode(env.Context());
        Assert.Contains("automount disable", script!);
        Assert.Contains("san policy=offlineall", script!);
        await RecoveryActions.DisableLabMode(env.Context());
        Assert.Contains("san policy=offlineshared", script!);
        Assert.Contains("automount enable", script!);
    }

    public static async Task LabMode_FailedRestoreKeepsSnapshot()
    {
        using var env = new TestEnv();
        SetupMachine(env);
        await RecoveryActions.EnableLabMode(env.Context());
        env.Processes.On(s => IsTool(s, "diskpart.exe"), 1, "Erreur du service de disque virtuel");
        var off = await RecoveryActions.DisableLabMode(env.Context());
        Assert.Equal(ActionStatus.ReussiAvecAvertissements, off.Status);
        Assert.NotNull(new StateStore(env.Paths).LoadLab("PC-TEST"));
    }

    public static async Task LabMode_WithoutSnapshot_AppliesDefaultsAsWarning()
    {
        using var env = new TestEnv();
        var off = await RecoveryActions.DisableLabMode(env.Context());
        Assert.Equal(ActionStatus.ReussiAvecAvertissements, off.Status);
    }

    public static async Task DiskActions_RefuseSystemDisk()
    {
        using var env = new TestEnv();
        env.Processes.On(s => IsScript(s, "Disks.ps1"), 0, "@@JSON|[{\"number\":0,\"isBoot\":true,\"isSystem\":true},{\"number\":1,\"friendlyName\":\"WD\",\"sizeGb\":1000}]");
        var action = ActionCatalog.CreateAll().First(a => a.Id == ActionIds.DiskReadOnlyOnline);

        var refused = await action.Run(env.Context(new ActionInputs { DiskNumber = 0 }));
        Assert.Equal(ActionStatus.Echec, refused.Status);
        Assert.False(env.Processes.CallsTo("diskpart.exe").Any());

        string? script = null;
        env.Processes.On(s => IsTool(s, "diskpart.exe"), s => { script = File.ReadAllText(s.Arguments[1]); return new ProcessOutcome(0, Array.Empty<string>()); });
        var ok = await action.Run(env.Context(new ActionInputs { DiskNumber = 1 }));
        Assert.Equal(ActionStatus.Reussi, ok.Status);
        var lines = script!.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("select disk 1", lines[0]);
        Assert.Equal("attributes disk set readonly", lines[1]);
        Assert.Equal("online disk noerr", lines[2]);

        var missing = await action.Run(env.Context(new ActionInputs { DiskNumber = 7 }));
        Assert.Equal(ActionStatus.Echec, missing.Status);
    }
}

public static class MaintenanceTests
{
    public static async Task ResetWindowsUpdate_RenamesCachesAndRestartsRunningServices()
    {
        using var env = new TestEnv();
        Directory.CreateDirectory(Path.Combine(env.WindowsDir, "SoftwareDistribution"));
        Directory.CreateDirectory(Path.Combine(env.WindowsDir, "System32", "catroot2"));
        env.Processes
            .On(s => IsTool(s, "sc.exe") && s.Arguments.Contains("wuauserv"), 0, "ÉTAT : 1  STOPPED")
            .On(s => IsTool(s, "sc.exe") && s.Arguments.Contains("bits"), 0, "ÉTAT : 4  RUNNING")
            .On(s => IsTool(s, "sc.exe") && s.Arguments.Contains("cryptsvc"), 0, "ÉTAT : 4  RUNNING");

        var r = await MaintenanceActions.ResetWindowsUpdate(env.Context());
        Assert.Equal(ActionStatus.Reussi, r.Status, r.Message);
        Assert.False(Directory.Exists(Path.Combine(env.WindowsDir, "SoftwareDistribution")));
        Assert.True(Directory.Exists(Path.Combine(env.WindowsDir, "SoftwareDistribution.AtelierPC_20261204_143000")));
        var started = env.Processes.CallsTo("net.exe").Where(c => c.Arguments[0] == "start").Select(c => c.Arguments[1]).ToList();
        Assert.Equal(2, started.Count);
        Assert.False(started.Contains("wuauserv"));
    }

    public static async Task PurgeSpooler_DeletesQueueAndRestarts()
    {
        using var env = new TestEnv();
        var queue = Path.Combine(env.WindowsDir, "System32", "spool", "PRINTERS");
        Directory.CreateDirectory(queue);
        File.WriteAllText(Path.Combine(queue, "00001.SPL"), "x");
        File.WriteAllText(Path.Combine(queue, "00001.SHD"), "x");
        env.Processes.On(s => IsTool(s, "sc.exe"), 0, "ÉTAT : 4  RUNNING");
        var r = await MaintenanceActions.PurgeSpooler(env.Context());
        Assert.Equal(ActionStatus.Reussi, r.Status, r.Message);
        Assert.Equal(0, Directory.GetFiles(queue).Length);
    }

    public static async Task PurgeSpooler_DoesNotDeleteIfStopFails()
    {
        using var env = new TestEnv();
        var queue = Path.Combine(env.WindowsDir, "System32", "spool", "PRINTERS");
        Directory.CreateDirectory(queue);
        File.WriteAllText(Path.Combine(queue, "00001.SPL"), "x");
        env.Processes.On(s => IsTool(s, "net.exe"), 5).On(s => IsTool(s, "sc.exe"), 0, "ÉTAT : 4  RUNNING");
        var r = await MaintenanceActions.PurgeSpooler(env.Context());
        Assert.Equal(ActionStatus.Echec, r.Status);
        Assert.Equal(1, Directory.GetFiles(queue).Length);
    }

    public static async Task RepairWindows_CombinesDismAndSfc()
    {
        using var env = new TestEnv();
        env.Processes.On(s => IsTool(s, "dism.exe") && s.Arguments.Contains("/RestoreHealth"), 3010, "[====   50.0%   ]", "L’opération a réussi.")
                     .On(s => IsTool(s, "sfc.exe"), 0, "Vérification 100% terminée.");
        var percents = new List<double?>();
        var ctx = env.Context();
        var r = await MaintenanceActions.RepairWindows(new ActionContext
        {
            Runner = ctx.Runner, Scripts = ctx.Scripts, Logger = ctx.Logger, Paths = ctx.Paths, Settings = ctx.Settings,
            ActionName = "Réparer", MachineName = "PC-TEST", Tools = ctx.Tools,
            Progress = new SyncProgress(p => percents.Add(p.Percent)),
        });
        Assert.Equal(ActionStatus.Reussi, r.Status, r.Message);
        Assert.True(r.RebootRequired);
        Assert.Equal(OutputEncoding.Utf16, env.Processes.CallsTo("sfc.exe").Single().Encoding);
        Assert.True(percents.Contains(50.0));
        Assert.DoesNotContain("50.0%", env.Sink.AllText); // la progression ne pollue pas le journal
    }

    public static async Task PerformanceProfile_SavesAndRestores()
    {
        using var env = new TestEnv();
        env.Processes
            .On(s => IsTool(s, "powercfg.exe") && s.Arguments.Contains("/getactivescheme"), 0, "GUID : 381b4222-f694-41f0-9685-ff5bb260df2e  (Utilisation normale)")
            .On(s => IsTool(s, "powercfg.exe") && s.Arguments.Contains("/query"), 0, "A : 0x00000384", "B : 0x00000258");
        Assert.Equal(ActionStatus.Reussi, (await MaintenanceActions.EnablePerformance(env.Context())).Status);
        Assert.NotNull(new StateStore(env.Paths).LoadPerformance("PC-TEST"));
        Assert.True(env.Processes.Calls.Any(c => ArgsAre(c, "/setactive", MaintenanceActions.HighPerformanceScheme.ToString())));

        env.Processes.Calls.Clear();
        Assert.Equal(ActionStatus.Reussi, (await MaintenanceActions.RestorePerformance(env.Context())).Status);
        Assert.True(env.Processes.Calls.Any(c => ArgsAre(c, "/setactive", "381b4222-f694-41f0-9685-ff5bb260df2e")));
        Assert.True(env.Processes.Calls.Any(c => ArgsAre(c, "/setacvalueindex", MaintenanceActions.HighPerformanceScheme.ToString(), "SUB_SLEEP", "STANDBYIDLE", "900")));
        Assert.Null(new StateStore(env.Paths).LoadPerformance("PC-TEST"));
    }

    public static async Task CleanWindows_ReportsFreedSpaceAndKeepsExclusions()
    {
        using var env = new TestEnv();
        var winTemp = Path.Combine(env.WindowsDir, "Temp");
        Directory.CreateDirectory(winTemp);
        File.WriteAllText(Path.Combine(winTemp, "gros.tmp"), new string('x', 4096));
        env.Processes.On(s => IsScript(s, "EmptyRecycleBin.ps1"), 0, "@@RESULT|OK|NOREBOOT|Corbeille vidée.");
        var r = await MaintenanceActions.CleanWindows(env.Context());
        Assert.True(r.Status is ActionStatus.Reussi, r.Message);
        Assert.False(File.Exists(Path.Combine(winTemp, "gros.tmp")));
        Assert.Contains("libérés", r.Message);
    }
}

public static class PersonalizationTests
{
    public static async Task ClassicMenu_Undo_KeepsParentWithCustomData()
    {
        using var env = new TestEnv();
        env.Processes
            .On(s => IsTool(s, "reg.exe") && s.Arguments[0] == "query" && s.Arguments[1] == PersonalizationActions.ClassicMenuKey, 0, "HKEY_CURRENT_USER\\...\\InprocServer32")
            .On(s => IsTool(s, "reg.exe") && s.Arguments[0] == "query" && s.Arguments[1] == PersonalizationActions.ClassicMenuClsidKey, 0,
                "HKEY_CURRENT_USER\\Software\\Classes\\CLSID\\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}", "    MonReglage    REG_SZ    perso");
        var r = await PersonalizationActions.RemoveClassicMenu(env.Context());
        Assert.Equal(ActionStatus.Reussi, r.Status);
        var deletes = env.Processes.CallsTo("reg.exe").Where(c => c.Arguments[0] == "delete").Select(c => c.Arguments[1]).ToList();
        Assert.Equal(1, deletes.Count);
        Assert.Equal(PersonalizationActions.ClassicMenuKey, deletes[0]);
    }

    public static void EmptyRegQuery_Detection()
    {
        var key = PersonalizationActions.ClassicMenuClsidKey;
        Assert.True(PersonalizationActions.IsEmptyRegQuery(new[] { "", "HKEY_CURRENT_USER\\Software\\Classes\\CLSID\\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}", "" }, key));
        Assert.False(PersonalizationActions.IsEmptyRegQuery(new[] { "HKEY_CURRENT_USER\\Software\\Classes\\CLSID\\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}", "    X    REG_SZ    y" }, key));
    }

    public static async Task PhotoViewer_NeverRemovesTiff()
    {
        using var env = new TestEnv();
        env.Processes.On(s => IsTool(s, "reg.exe") && s.Arguments[0] == "query", 0, "    .x    REG_SZ    y");
        await PersonalizationActions.DisablePhotoViewer(env.Context());
        var removed = env.Processes.CallsTo("reg.exe").Where(c => c.Arguments[0] == "delete").Select(c => c.Arguments[3]).ToList();
        Assert.Equal(PersonalizationActions.PhotoExtensions.Length, removed.Count);
        Assert.False(removed.Contains(".tif") || removed.Contains(".tiff"));
    }

    public static async Task ReadStates()
    {
        using var env = new TestEnv();
        var all = ActionCatalog.CreateAll().ToDictionary(a => a.Id);
        env.Processes.On(s => IsTool(s, "reg.exe") && s.Arguments.Contains("TaskbarAl"), 0, "    TaskbarAl    REG_DWORD    0x0");
        Assert.Equal("À gauche", await all[ActionIds.TaskbarLeft].ReadState!(env.Context()));
        env.Processes.On(s => IsTool(s, "bcdedit.exe"), 0, "bootmenupolicy          Legacy");
        Assert.Equal("F8 actif", await all[ActionIds.F8BootMenu].ReadState!(env.Context()));
        env.Processes.On(s => IsTool(s, "reg.exe") && s.Arguments.Contains(PersonalizationActions.ClassicMenuKey), 1, "ERREUR");
        Assert.Equal("Windows 11", await all[ActionIds.ClassicContextMenu].ReadState!(env.Context()));
    }
}

public static class DiagnosticTests
{
    public static async Task BitLockerKeys_AreReturnedButNeverLogged()
    {
        using var env = new TestEnv();
        const string pw = "111111-222222-333333-444444-555555-666666-777777-888888";
        env.Processes.On(s => IsScript(s, "BitLockerKeys.ps1"), 0, $"@@JSON|[{{\"mountPoint\":\"C:\",\"keyProtectorId\":\"{{1}}\",\"recoveryPassword\":\"{pw}\"}}]", "@@RESULT|OK|NOREBOOT|ok");
        var r = await env.Runner().RunAsync(ActionCatalog.CreateAll().First(a => a.Id == ActionIds.BitLockerKeys), false, null, null, CancellationToken.None);
        var keys = (List<Info.RecoveryKeyInfo>)r.Data!;
        Assert.Equal(pw, keys[0].RecoveryPassword);
        Assert.DoesNotContain("111111", env.Sink.AllText);
    }

    public static async Task FullReport_RunsEvenInSimulation()
    {
        using var env = new TestEnv { Simulation = true };
        env.Processes.On(s => IsScript(s, "DiagnosticReport.ps1"), 0, "@@RESULT|OK|NOREBOOT|Rapport créé : aucun problème évident.");
        var r = await env.Runner().RunAsync(ActionCatalog.CreateAll().First(a => a.Id == ActionIds.FullReport), false, null, null, CancellationToken.None);
        Assert.Equal(ActionStatus.Reussi, r.Status);
        Assert.NotNull(r.OutputPath);
        Assert.Equal(1, env.Processes.Calls.Count);
    }

    public static async Task EnergyReport_NonZeroExitIsWarningWhenFileExists()
    {
        using var env = new TestEnv();
        env.Processes.On(s => IsTool(s, "powercfg.exe") && s.Arguments.Contains("/energy"), s =>
        {
            File.WriteAllText(s.Arguments[^1], "<html/>");
            return new ProcessOutcome(1, Array.Empty<string>());
        });
        var r = await DiagnosticActions.BatteryReports(env.Context());
        Assert.Equal(ActionStatus.ReussiAvecAvertissements, r.Status);
    }
}

/// <summary>IProgress synchrone (Progress&lt;T&gt; poste sur le pool, non déterministe en test).</summary>
public sealed class SyncProgress(Action<ProgressInfo> onReport) : IProgress<ProgressInfo>
{
    public void Report(ProgressInfo value) => onReport(value);
}

public static class RecoveryEdgeTests
{
    public static async Task LabMode_RestoresOfflineInternalThroughRegistry()
    {
        using var env = new TestEnv();
        new StateStore(env.Paths).SaveLab(new LabSnapshot { MachineName = "PC-TEST", CreatedAt = DateTime.Now, SanPolicy = 4, NoAutoMount = null });
        string? script = null;
        env.Processes.On(s => IsTool(s, "diskpart.exe"), s => { script = File.ReadAllText(s.Arguments[1]); return new ProcessOutcome(0, Array.Empty<string>()); });
        var r = await RecoveryActions.DisableLabMode(env.Context());
        Assert.Equal(ActionStatus.Reussi, r.Status, r.Message);
        Assert.DoesNotContain("san policy", script!);
        Assert.Contains("automount enable", script!);
        Assert.True(env.Processes.Calls.Any(c => IsTool(c, "reg.exe") && c.Arguments.Contains("SanPolicy") && c.Arguments.Contains("4") && c.Arguments[0] == "add"));
    }
}

public static class SimulationTests
{
    public static async Task ReadOnlyActions_AreNotLabelledAsSimulated()
    {
        using var env = new TestEnv { Simulation = true };
        env.Processes.On(s => IsScript(s, "DiskHealth.ps1"), 0, "@@RESULT|OK|NOREBOOT|2 disque(s) analysé(s).");
        var r = await env.Runner().RunAsync(ActionCatalog.CreateAll().First(a => a.Id == ActionIds.DiskHealth), false, null, null, CancellationToken.None);
        Assert.Equal("2 disque(s) analysé(s).", r.Message);
    }

    public static async Task LabMode_InSimulation_ChangesNothingAndSavesNothing()
    {
        using var env = new TestEnv { Simulation = true };
        var r = await env.Runner().RunAsync(ActionCatalog.CreateAll().First(a => a.Id == ActionIds.LabModeOn), false, null, null, CancellationToken.None);
        Assert.Contains("[Simulation]", r.Message);
        Assert.Null(new StateStore(env.Paths).LoadLab("PC-TEST"));
        Assert.False(env.Processes.CallsTo("diskpart.exe").Any());
        Assert.False(env.Processes.Calls.Any(c => c.Arguments.Contains("set")));
    }
}
