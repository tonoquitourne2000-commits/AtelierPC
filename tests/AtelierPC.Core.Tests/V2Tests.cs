using AtelierPC.Core.Actions;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Config;
using AtelierPC.Core.Diagnostics;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Info;
using AtelierPC.Core.Model;
using AtelierPC.Core.Reports;
using static AtelierPC.Core.Tests.FakeProcessRunner;

namespace AtelierPC.Core.Tests;

/// <summary>Données SMART de test, au format JSON de smartctl 7.x.</summary>
public static class SmartSamples
{
    public const string Scan = """
        {"json_format_version":[1,0],"devices":[
          {"name":"/dev/sda","info_name":"/dev/sda","type":"nvme","protocol":"NVMe"},
          {"name":"/dev/sdb","info_name":"/dev/sdb","type":"sat","protocol":"ATA"},
          {"name":"/dev/sdc","info_name":"/dev/sdc","type":"sat","protocol":"ATA","open_error":"No such device"}]}
        """;

    public const string Nvme = """
        {"smartctl":{"version":[7,5],"exit_status":0},"device":{"name":"/dev/sda","info_name":"/dev/sda","type":"nvme","protocol":"NVMe"},
         "model_name":"Samsung SSD 980 1TB","serial_number":"S64ANS0T123456","firmware_version":"3B4QFXO7",
         "nvme_total_capacity":1000204886016,"smart_status":{"passed":true},
         "nvme_smart_health_information_log":{"critical_warning":0,"temperature":38,"available_spare":100,"available_spare_threshold":10,
           "percentage_used":3,"data_units_read":20480000,"data_units_written":30720000,"power_cycles":1500,"power_on_hours":4200,
           "unsafe_shutdowns":40,"media_errors":0,"num_err_log_entries":0},
         "temperature":{"current":38},"power_on_time":{"hours":4200},"power_cycle_count":1500}
        """;

    public static string Hdd(long reallocated, long pending, int reallocValue = 200, bool passed = true) => $$$"""
        {"smartctl":{"version":[7,5],"exit_status":0},"device":{"name":"/dev/sdb","info_name":"/dev/sdb","type":"sat","protocol":"ATA"},
         "model_name":"WDC WD10EZEX-00BBHA0","serial_number":"WD-WCC6Y0ABCDEF","firmware_version":"01.01A01",
         "user_capacity":{"bytes":1000204886016},"rotation_rate":7200,"smart_status":{"passed":{{{(passed ? "true" : "false")}}}},
         "ata_smart_attributes":{"table":[
           {"id":1,"name":"Raw_Read_Error_Rate","value":200,"worst":200,"thresh":51,"when_failed":"","flags":{"prefailure":true},"raw":{"value":0,"string":"0"}},
           {"id":5,"name":"Reallocated_Sector_Ct","value":{{{reallocValue}}},"worst":{{{reallocValue}}},"thresh":140,"when_failed":"","flags":{"prefailure":true},"raw":{"value":{{{reallocated}}},"string":"{{{reallocated}}}"}},
           {"id":9,"name":"Power_On_Hours","value":50,"worst":50,"thresh":0,"when_failed":"","flags":{"prefailure":false},"raw":{"value":36000,"string":"36000"}},
           {"id":194,"name":"Temperature_Celsius","value":110,"worst":95,"thresh":0,"when_failed":"","flags":{"prefailure":false},"raw":{"value":33,"string":"33"}},
           {"id":197,"name":"Current_Pending_Sector","value":200,"worst":200,"thresh":0,"when_failed":"","flags":{"prefailure":false},"raw":{"value":{{{pending}}},"string":"{{{pending}}}"}},
           {"id":198,"name":"Offline_Uncorrectable","value":200,"worst":200,"thresh":0,"when_failed":"","flags":{"prefailure":false},"raw":{"value":0,"string":"0"}}]},
         "temperature":{"current":33},"power_on_time":{"hours":36000},"power_cycle_count":2100}
        """;

    public const string SataSsd = """
        {"device":{"name":"/dev/sdb","type":"sat","protocol":"ATA"},"model_name":"Crucial_CT500MX500","serial_number":"1234ABCD",
         "rotation_rate":0,"smart_status":{"passed":true},
         "ata_smart_attributes":{"table":[
           {"id":202,"name":"Percent_Lifetime_Remain","value":8,"worst":8,"thresh":1,"flags":{"prefailure":false},"raw":{"value":92,"string":"92"}},
           {"id":246,"name":"Total_LBAs_Written","value":100,"worst":100,"thresh":0,"flags":{"prefailure":false},"raw":{"value":19531250000,"string":"19531250000"}}]},
         "temperature":{"current":41}}
        """;

    public const string Disks = """[{"number":0,"friendlyName":"Samsung SSD 980 1TB","busType":"NVMe","sizeGb":931.5,"sizeBytes":1000204886016,"serialNumber":"0025_3881_8150_9F2C.","isSystem":true,"isBoot":true,"letters":"C:"},{"number":1,"friendlyName":"WDC WD10EZEX","busType":"SATA","sizeGb":931.5,"sizeBytes":1000204886016,"serialNumber":"     WD-WCC6Y0ABCDEF","letters":"D:"}]""";

    public static void InstallSmartctl(TestEnv env)
    {
        var p = env.Paths.Resolve(SmartService.RelativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, "fake");
    }

    public static void ProgramSmart(TestEnv env, string hddJson)
    {
        InstallSmartctl(env);
        env.Processes.On(s => IsScript(s, "Disks.ps1"), 0, "@@JSON|" + Disks);
        env.Processes.On(s => IsTool(s, "smartctl.exe") && s.Arguments.Contains("--scan-open"), 0, Scan.ReplaceLineEndings(" "));
        env.Processes.On(s => IsTool(s, "smartctl.exe") && s.Arguments.Contains("/dev/sda"), 0, Nvme.ReplaceLineEndings(" "));
        env.Processes.On(s => IsTool(s, "smartctl.exe") && s.Arguments.Contains("/dev/sdb"), 0, hddJson.ReplaceLineEndings(" "));
    }
}

public static class SmartTests
{
    public static void Scan_SkipsUnopenableDevices()
    {
        var list = SmartParser.ParseScan(SmartSamples.Scan);
        Assert.Equal(2, list.Count);
        Assert.Equal("nvme", list[0].Type);
        Assert.Equal(0, SmartParser.ParseScan("pas du json").Count);
    }

    public static void Nvme_IsParsedAndHealthy()
    {
        var r = SmartParser.ParseReport(SmartSamples.Nvme, 0)!;
        Assert.True(r.IsNvme && r.IsSsd);
        Assert.Equal("Samsung SSD 980 1TB", r.Model);
        Assert.Equal(38, r.TemperatureC);
        Assert.Equal(4200L, r.PowerOnHours);
        Assert.Equal(1000204886016L, r.CapacityBytes);
        var e = SmartEvaluator.Evaluate(r);
        Assert.Equal(DiskHealth.Bon, e.Health);
        Assert.Equal(97, e.LifePercent);
        // 30 720 000 unités × 512 000 octets = 15,7 To
        Assert.True(Math.Abs(e.TerabytesWritten!.Value - 15.73) < 0.01);
    }

    public static void Hdd_ReallocatedSectors_GiveCaution()
    {
        var r = SmartParser.ParseReport(SmartSamples.Hdd(8, 0), 0)!;
        Assert.False(r.IsSsd);
        Assert.Equal("Disque dur 7200 tr/min", r.MediaLabel);
        Assert.Equal("Secteurs réalloués", r.Attribute(5)!.FrenchName);
        var e = SmartEvaluator.Evaluate(r);
        Assert.Equal(DiskHealth.Prudence, e.Health);
        Assert.Contains("réalloué", string.Join(" ", e.Reasons));
        Assert.True(e.Advice.Count > 0);
    }

    public static void Hdd_FailedOrBelowThreshold_IsBad()
    {
        Assert.Equal(DiskHealth.Mauvais, SmartEvaluator.Evaluate(SmartParser.ParseReport(SmartSamples.Hdd(0, 0, passed: false), 8)!).Health);
        // Attribut de pré-défaillance sous son seuil (100 ≤ 140).
        Assert.Equal(DiskHealth.Mauvais, SmartEvaluator.Evaluate(SmartParser.ParseReport(SmartSamples.Hdd(2000, 0, reallocValue: 100), 0)!.With(5, 120)).Health);
        Assert.Equal(DiskHealth.Bon, SmartEvaluator.Evaluate(SmartParser.ParseReport(SmartSamples.Hdd(0, 0, reallocValue: 200), 0)!).Health);
    }

    public static void SataSsd_LifeAndWrites()
    {
        var r = SmartParser.ParseReport(SmartSamples.SataSsd, 0)!;
        Assert.Equal("SSD SATA", r.MediaLabel);
        var e = SmartEvaluator.Evaluate(r);
        Assert.Equal(8, e.LifePercent);
        Assert.Equal(DiskHealth.Prudence, e.Health);
        Assert.True(Math.Abs(e.TerabytesWritten!.Value - 10.0) < 0.01);
    }

    public static void NoSmartData_IsUnknown()
    {
        var r = SmartParser.ParseReport("""{"device":{"name":"/dev/sdd","type":"scsi"},"model_name":"USB Disk"}""", 4)!;
        Assert.Equal(DiskHealth.Inconnu, SmartEvaluator.Evaluate(r).Health);
        Assert.Null(SmartParser.ParseReport("{", 0));
        Assert.True(SmartParser.IsFatal(2));
        Assert.False(SmartParser.IsFatal(4));
        Assert.Equal(2, SmartParser.DescribeExitStatus(64 | 8).Count);
    }

    public static void DiskMatcher_SerialThenDeviceName()
    {
        Assert.Equal(0, DiskMatcher.NumberFromDeviceName("/dev/sda"));
        Assert.Equal(25, DiskMatcher.NumberFromDeviceName("/dev/sdz"));
        Assert.Equal(26, DiskMatcher.NumberFromDeviceName("/dev/sdaa"));
        Assert.Null(DiskMatcher.NumberFromDeviceName("/dev/nvme0"));
        var disks = DiskInfo.ListFromJson(SmartSamples.Disks);
        Assert.Equal(1000204886016L, disks[0].SizeBytes);
        // Le n° de série Windows du disque dur est précédé d'espaces : il doit quand même correspondre.
        var hdd = SmartParser.ParseReport(SmartSamples.Hdd(0, 0).Replace("/dev/sdb", "/dev/sdq"), 0)!;
        Assert.Equal(1, DiskMatcher.Match(hdd, disks)!.Number);
        // NVMe : Windows donne un identifiant EUI et non le n° de série → repli sur /dev/sda = disque 0.
        Assert.Equal(0, DiskMatcher.Match(SmartParser.ParseReport(SmartSamples.Nvme, 0)!, disks)!.Number);
        // Nom de périphérique inconnu (/dev/nvme0) : repli sur le modèle et la capacité.
        Assert.Equal(0, DiskMatcher.Match(SmartParser.ParseReport(SmartSamples.Nvme.Replace("/dev/sda", "/dev/nvme0"), 0)!, disks)!.Number);
    }

    public static async Task SmartAction_WritesReportAndSummary()
    {
        using var env = new TestEnv();
        SmartSamples.ProgramSmart(env, SmartSamples.Hdd(8, 2));
        var r = await DiskActions.RunSmart(env.Context());
        Assert.Equal(ActionStatus.ReussiAvecAvertissements, r.Status);
        Assert.Contains("prudence", r.Message);
        Assert.True(File.Exists(r.OutputPath!));
        var html = File.ReadAllText(r.OutputPath!);
        Assert.Contains("Samsung SSD 980 1TB", html);
        Assert.Contains("Secteurs en attente de réallocation", html);
        var summary = DiskActions.LoadSummary(env.Paths, "PC-TEST")!;
        Assert.Equal(2, summary.Disks.Count);
        Assert.True(summary.Disks[0].IsSystem && summary.Disks[0].IsNvme);
        // smartctl est appelé en lecture seule, sans jamais d'option d'écriture (-s, -t, -o…).
        foreach (var c in env.Processes.CallsTo("smartctl.exe"))
        {
            Assert.True(c.ReadOnly);
            Assert.False(c.Arguments.Any(a => a is "-s" or "-t" or "-o" or "-S" or "--set"));
        }
    }

    public static async Task SmartAction_WithoutSmartctl_FallsBack()
    {
        using var env = new TestEnv();
        env.Processes.On(s => IsScript(s, "DiskHealth.ps1"), 0, "@@RESULT|OK|NOREBOOT|1 disque en bonne santé.");
        var r = await DiskActions.RunSmart(env.Context());
        Assert.Equal(ActionStatus.ReussiAvecAvertissements, r.Status);
        Assert.Contains("Outil SMART absent", r.Message);
    }

    private static SmartReport With(this SmartReport r, int id, int value) => new()
    {
        DeviceName = r.DeviceName, DeviceType = r.DeviceType, Protocol = r.Protocol, Model = r.Model, Serial = r.Serial,
        RotationRate = r.RotationRate, SmartPassed = r.SmartPassed, ExitStatus = r.ExitStatus,
        Attributes = r.Attributes.Select(a => a.Id == id ? a with { Value = value, Threshold = 140 } : a).ToList(),
    };
}

/// <summary>Lecteur en mémoire avec zones illisibles programmées.</summary>
public sealed class FakeDisk(long length, params long[] badOffsets) : IBlockReader
{
    public long Length { get; } = length;
    public int Reads;
    public bool Disposed;
    public int Read(Span<byte> buffer, long offset)
    {
        Interlocked.Increment(ref Reads);
        if (badOffsets.Contains(offset)) throw new IOException("Erreur de données (contrôle de redondance cyclique).");
        buffer.Fill(0xAB);
        return buffer.Length;
    }
    public void Dispose() => Disposed = true;
}

public static class SurfaceScanTests
{
    public static void QuickPlan_CoversEdgesAndSamples()
    {
        long size = 500L * 1024 * 1024 * 1024; // 500 Gio
        var plan = SurfaceScanner.PlanOffsets(size, ScanMode.Rapide);
        Assert.True(plan.Count <= 64 * 2 + SurfaceScanner.QuickSamples && plan.Count > 1000);
        Assert.Equal(0L, plan[0]);
        Assert.Equal(size - SurfaceScanner.BlockSize, plan[^1]);
        Assert.True(plan.All(o => o % SurfaceScanner.BlockSize == 0));
        Assert.True(plan.SequenceEqual(plan.OrderBy(o => o).Distinct()));
        Assert.Equal(10, SurfaceScanner.PlanOffsets(10L * 1024 * 1024, ScanMode.Complete).Count);
        Assert.Equal(0, SurfaceScanner.PlanOffsets(1000, ScanMode.Rapide).Count);
    }

    public static void Scan_CountsErrorsAndNeverStops()
    {
        long mb = SurfaceScanner.BlockSize;
        var disk = new FakeDisk(100 * mb, 10 * mb, 50 * mb);
        var r = SurfaceScanner.Run(disk, ScanMode.Complete, null, CancellationToken.None);
        Assert.Equal(100, disk.Reads);
        Assert.Equal(2, r.Errors);
        Assert.Equal(98, r.BlocksRead);
        Assert.Equal(DiskHealth.Mauvais, r.Verdict);
        Assert.Contains("ILLISIBLE", r.Summary);
        Assert.True(r.ErrorOffsets.SequenceEqual(new[] { 10 * mb, 50 * mb }));
    }

    public static void Scan_HealthyAndCancelled()
    {
        long mb = SurfaceScanner.BlockSize;
        var ok = SurfaceScanner.Run(new FakeDisk(20 * mb), ScanMode.Complete, null, CancellationToken.None);
        Assert.Equal(DiskHealth.Bon, ok.Verdict);
        Assert.Equal(100.0, ok.CoveragePercent);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var c = SurfaceScanner.Run(new FakeDisk(20 * mb), ScanMode.Complete, null, cts.Token);
        Assert.True(c.Cancelled);
        Assert.Equal(0, c.BlocksRead);
    }

    public static void Scan_AbortsAfterTooManyErrors()
    {
        long mb = SurfaceScanner.BlockSize;
        var bad = Enumerable.Range(0, 200).Select(i => i * mb).ToArray();
        var r = SurfaceScanner.Run(new FakeDisk(300 * mb, bad), ScanMode.Complete, null, CancellationToken.None);
        Assert.True(r.AbortedTooManyErrors);
        Assert.Equal(SurfaceScanner.MaxErrorsBeforeAbort, r.Errors);
    }

    public static async Task SurfaceAction_UsesDiskSizeAndWritesReport()
    {
        using var env = new TestEnv();
        env.Processes.On(s => IsScript(s, "Disks.ps1"), 0, "@@JSON|" + """[{"number":2,"friendlyName":"Client","sizeGb":0.1,"sizeBytes":104857600}]""");
        FakeDisk? opened = null;
        var previous = DiskActions.OpenDisk;
        DiskActions.OpenDisk = (n, len) => opened = new FakeDisk(len, 3L * SurfaceScanner.BlockSize);
        try
        {
            var r = await DiskActions.RunSurface(env.Context(new ActionInputs { DiskNumber = 2 }), ScanMode.Complete);
            Assert.Equal(ActionStatus.ReussiAvecAvertissements, r.Status);
            Assert.True(opened!.Disposed);
            Assert.Equal(100, opened.Reads);
            Assert.True(File.ReadAllText(r.OutputPath!).Contains("Zone illisible"));
            Assert.Contains("Zone illisible", env.Sink.AllText);
            Assert.Equal(ActionStatus.Echec, (await DiskActions.RunSurface(env.Context(new ActionInputs { DiskNumber = 7 }), ScanMode.Rapide)).Status);
            Assert.Equal(ActionStatus.Echec, (await DiskActions.RunSurface(env.Context(), ScanMode.Rapide)).Status);
        }
        finally { DiskActions.OpenDisk = previous; }
    }
}

public static class RescueTests
{
    public static void Validate_RefusesSameDriveAndMissingSource()
    {
        using var env = new TestEnv();
        Assert.NotNull(DiskActions.ValidateRescue(null, "x"));
        Assert.Contains("n'existe pas", DiskActions.ValidateRescue(Path.Combine(env.Root, "absent"), env.Root)!);
        // Sous Linux tous les chemins partagent la racine « / » : même lecteur → refus.
        Assert.Contains("autre lecteur", DiskActions.ValidateRescue(env.Root, Path.Combine(env.Root, "dest"))!);
    }

    public static void RobocopyArgs_AreSafe()
    {
        var args = DiskActions.RobocopyArgs(@"E:\", @"F:\Sauvetage", @"F:\log.txt");
        Assert.Equal(@"E:\", args[0]);
        Assert.True(args.Contains("/R:1") && args.Contains("/W:1") && args.Contains("/XJ") && args.Contains("/COPY:DAT"));
        // Jamais d'option qui supprime ou déplace : /MIR, /PURGE, /MOV, /MOVE.
        Assert.False(args.Any(a => a is "/MIR" or "/PURGE" or "/MOV" or "/MOVE"));
        Assert.Equal(RobocopyOutcome.NothingToCopy, ExitCodes.Robocopy(0));
        Assert.Equal(RobocopyOutcome.Success, ExitCodes.Robocopy(3));
        Assert.Equal(RobocopyOutcome.Partial, ExitCodes.Robocopy(9));
        Assert.Equal(RobocopyOutcome.Fatal, ExitCodes.Robocopy(16));
        Assert.Contains("Sauvetage_Documents_2026-12-04_1430", DiskActions.RescueTarget("/home/client/Documents", "/mnt/usb", new DateTime(2026, 12, 4, 14, 30, 0)));
    }
}

public static class BenchTests
{
    public static void Cpu_And_Ram_ProduceValues()
    {
        var cpu = CpuBench.Run(null, CancellationToken.None, TimeSpan.FromMilliseconds(150));
        Assert.True(cpu.SingleThread > 0 && cpu.MultiThread >= cpu.SingleThread * 0.5);
        Assert.Equal(Environment.ProcessorCount, cpu.Threads);
        var ram = RamBench.Run(null, CancellationToken.None, 8, TimeSpan.FromMilliseconds(100));
        Assert.True(ram.CopyGBps > 0 && ram.LatencyNs > 0);
    }

    public static void Cpu_Cancels()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => CpuBench.Run(null, cts.Token, TimeSpan.FromSeconds(5)));
    }

    public static void Disk_MeasuresAndDeletesFile()
    {
        using var env = new TestEnv();
        var dir = Path.Combine(env.Root, "bench");
        var r = DiskBench.Run(dir, 8, TimeSpan.FromMilliseconds(100), null, CancellationToken.None, bypassCache: false);
        Assert.True(r.SeqReadMBps > 0 && r.SeqWriteMBps > 0 && r.Random4kReadIops > 0 && r.Random4kWriteIops > 0 && r.Random4kReadIopsQd32 > 0);
        Assert.False(File.Exists(Path.Combine(dir, DiskBench.FileName)));
    }

    public static void Store_KeepsEachResult()
    {
        using var env = new TestEnv();
        var store = new BenchStore(env.Paths);
        store.Update("PC-TEST", b => b.Cpu = new CpuBenchResult { SingleThread = 900, MultiThread = 7000, Threads = 8 });
        store.Update("PC-TEST", b => b.Ram = new RamBenchResult { CopyGBps = 12 });
        var all = store.Load("PC-TEST");
        Assert.Equal(900.0, all.Cpu!.SingleThread);
        Assert.Equal(12.0, all.Ram!.CopyGBps);
        Assert.Null(store.Load("AUTRE").Cpu);
    }

    public static async Task DiskAction_RefusedOnBadSystemDisk_AndSimulated()
    {
        using var env = new TestEnv();
        env.Processes.On(s => IsScript(s, "Disks.ps1"), 0, "@@JSON|" + """[{"number":1,"friendlyName":"WDC","sizeGb":931.5,"serialNumber":"WD-WCC6Y0ABCDEF","isSystem":true,"isBoot":true}]""");
        SmartSamples.InstallSmartctl(env);
        env.Processes.On(s => IsTool(s, "smartctl.exe") && s.Arguments.Contains("--scan-open"), 0, """{"devices":[{"name":"/dev/sdb","type":"sat"}]}""");
        env.Processes.On(s => IsTool(s, "smartctl.exe") && s.Arguments.Contains("/dev/sdb"), 8, SmartSamples.Hdd(0, 0, passed: false).ReplaceLineEndings(" "));
        var r = await BenchActions.RunDisk(env.Context());
        Assert.Equal(ActionStatus.Echec, r.Status);
        Assert.Contains("mauvais état", r.Message);

        using var env2 = new TestEnv { Simulation = true };
        var ctx = env2.Context();
        Assert.Equal(ActionStatus.Reussi, (await BenchActions.RunDisk(ctx)).Status);
        Assert.Equal(1, ctx.SimulatedCount);
    }
}

public static class ReportTests
{
    public static void Html_IsEscapedAndComplete()
    {
        var h = new HtmlReport("Titre <b>", "Sous-titre & co", "FH Informatique 54")
            .Score(72, "Bon", "Commentaire")
            .Section("Section")
            .KeyValues(new (string, string?)[] { ("Clé", "<script>alert(1)</script>"), ("Vide", null) })
            .Table(new[] { "A" }, new (IReadOnlyList<string>, CheckStatus?)[] { (new[] { "x\"y" }, CheckStatus.Probleme) })
            .Checks(new[] { new CheckItem("c", "t", CheckStatus.Attention, "d", "conseil") });
        var html = h.Build(new DateTime(2026, 12, 9, 10, 0, 0));
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("Titre &lt;b&gt;", html);
        Assert.DoesNotContain("Vide", html);
        Assert.Contains("lang=\"fr\"", html);
        Assert.Contains("09/12/2026 à 10:00", html);
        Assert.Contains("class=\"score info\"", html);
    }
}

public static class ScoreTests
{
    public static DiagnosticData GoodPc() => new()
    {
        OsCaption = "Microsoft Windows 11 Professionnel", OsBuild = 26100, OsDisplayVersion = "24H2", IsWindows11 = true,
        Activated = true, LastUpdate = "2026-11-20", RamGb = 15.8, CpuName = "Intel Core i5-12400", CpuCores = 6, CpuThreads = 12,
        DefenderRealtime = true, DefenderSignatureAgeDays = 1, FirewallOff = new List<string>(), UacEnabled = true, SecureBoot = true,
        TpmPresent = true, TpmVersion = "2.0", BatteryPresent = false, Crashes30d = 0, WheaErrors30d = 0, UnexpectedShutdowns30d = 0,
        DiskErrors30d = 0, SystemDrive = "C:", Volumes = { new VolumeInfo { Letter = "C:", SizeGb = 475, FreeGb = 300 } },
    };

    public static List<DiskHealthLine> NvmeOk() => new() { new DiskHealthLine { Number = 0, Model = "SSD", Media = "SSD NVMe", Health = DiskHealth.Bon, IsSystem = true, IsSsd = true, IsNvme = true } };

    public static void GoodPc_IsExcellent_AndBatteryIsReweighted()
    {
        var s = PcScoreCalculator.Compute(GoodPc(), NvmeOk(), null, 45, new DateTime(2026, 12, 9), "PC-TEST");
        Assert.True(s.Total >= 85, $"note {s.Total}");
        Assert.Equal("Excellent", s.Grade);
        Assert.False(s.UsedBenchmarks);
        var bat = s.Categories.Single(c => c.Name.StartsWith("Batterie"));
        Assert.Equal(5.0, bat.Max); // pas de batterie : seuls les 5 points de température restent
    }

    public static void BadDisk_CapsScore_And_Recommends()
    {
        var disks = NvmeOk();
        disks[0].Health = DiskHealth.Mauvais;
        var s = PcScoreCalculator.Compute(GoodPc(), disks, null, null, new DateTime(2026, 12, 9), "PC-TEST");
        Assert.True(s.Total <= 45);
        Assert.Equal("À revoir", s.Grade);
        Assert.Contains("plafonnée", s.Recommendations[0]);
    }

    public static void OldPc_GetsUsefulRecommendations()
    {
        var d = GoodPc();
        d.IsWindows11 = false; d.OsDisplayVersion = "22H2"; d.Activated = false; d.LastUpdate = "2026-01-01"; d.RamGb = 4;
        d.DefenderRealtime = false; d.FirewallOff = new List<string> { "Public" }; d.Crashes30d = 3;
        d.BatteryPresent = true; d.BatteryDesignMwh = 50000; d.BatteryFullMwh = 25000;
        d.Volumes[0].FreeGb = 10;
        var disks = new List<DiskHealthLine> { new() { Model = "HDD", Media = "Disque dur", Health = DiskHealth.Prudence, IsSystem = true } };
        var s = PcScoreCalculator.Compute(d, disks, null, 92, new DateTime(2026, 12, 9), "PC-TEST");
        Assert.True(s.Total < 50, $"note {s.Total}");
        var all = string.Join("\n", s.Recommendations);
        foreach (var expected in new[] { "SSD", "mémoire", "Activer Windows", "antivirus", "pare-feu", "batterie", "Températures", "Windows 11", "espace" })
            Assert.True(all.Contains(expected, StringComparison.OrdinalIgnoreCase), $"Recommandation manquante : {expected}");
        Assert.Equal(50, d.BatteryHealthPercent);
    }

    public static void Benchmarks_AreUsedWhenPresent()
    {
        var bench = new BenchResults
        {
            Cpu = new CpuBenchResult { SingleThread = 1000, MultiThread = 8000, Threads = 12 },
            Disk = new DiskBenchResult { SeqReadMBps = 3000, Random4kReadIops = 15000 },
        };
        var s = PcScoreCalculator.Compute(GoodPc(), NvmeOk(), bench, 50, new DateTime(2026, 12, 9), "PC-TEST");
        Assert.True(s.UsedBenchmarks);
        var perf = s.Categories.Single(c => c.Name == "Performances");
        Assert.True(perf.Points >= 28, $"performances {perf.Points}");
        Assert.Equal("Bon", PcScoreCalculator.GradeFor(70));
        Assert.Equal("Moyen", PcScoreCalculator.GradeFor(69));
    }

    public static void Analyzer_FlagsProblems()
    {
        var d = GoodPc();
        d.DefenderRealtime = false;
        d.DevicesInError.Add(new DeviceError { Name = "Contrôleur vidéo", Code = 28 });
        d.Gpus.Add(new GpuInfo { Name = "Carte graphique de base Microsoft" });
        var checks = DiagnosticAnalyzer.Analyze(d, NvmeOk(), null, 95, null, new DateTime(2026, 12, 9));
        Assert.Equal(CheckStatus.Probleme, checks.Single(c => c.Title == "Antivirus").Status);
        Assert.Contains("pilote non installé", checks.Single(c => c.Title == "Périphériques en erreur").Detail);
        Assert.Contains("pilote du fabricant", checks.Single(c => c.Title == "Carte graphique").Advice!);
        Assert.Equal(CheckStatus.Probleme, checks.Single(c => c.Title == "Température processeur").Status);
    }

    public static async Task FullDiagnostic_ProducesReportAndScore()
    {
        using var env = new TestEnv();
        var json = System.Text.Json.JsonSerializer.Serialize(GoodPc(), JsonStore.Options).ReplaceLineEndings(" ");
        env.Processes.On(s => IsScript(s, "FullDiagnostic.ps1"), 0, "@@STEP|Système", "@@JSON|" + json);
        var r = await PcDiagnosticActions.RunFullDiagnostic(env.Context(new ActionInputs { CpuTemperatureC = 48 }));
        Assert.True(r.Status is ActionStatus.Reussi or ActionStatus.ReussiAvecAvertissements, r.Message);
        var outcome = (DiagnosticOutcome)r.Data!;
        Assert.True(outcome.Score.Total > 0);
        Assert.Contains("Note", r.Message);
        Assert.True(File.Exists(r.OutputPath!));
        Assert.Contains("Diagnostic complet du PC", File.ReadAllText(r.OutputPath!));
        Assert.Equal(outcome.Score.Total, new ScoreStore(env.Paths).Load("PC-TEST")!.Total);
    }

    public static async Task FullDiagnostic_FailsWithoutData()
    {
        using var env = new TestEnv();
        env.Processes.On(s => IsScript(s, "FullDiagnostic.ps1"), 1, "@@ERROR|Accès refusé");
        Assert.Equal(ActionStatus.Echec, (await PcDiagnosticActions.RunFullDiagnostic(env.Context())).Status);
    }

    public static async Task OemKey_IsShownButNeverLogged()
    {
        using var env = new TestEnv();
        env.Processes.On(s => IsScript(s, "OemKey.ps1"), 0, """@@JSON|{"key":"W269N-WFGWX-YVC9B-4J6C9-T83GX","description":"Windows 11 Professional OEM:DM"}""", "@@RESULT|OK|NOREBOOT|Clé trouvée.");
        var r = await PcDiagnosticActions.RunOemKey(env.Context());
        Assert.Equal(ActionStatus.Reussi, r.Status);
        var keys = (List<RecoveryKeyInfo>)r.Data!;
        Assert.Equal("W269N-WFGWX-YVC9B-4J6C9-T83GX", keys[0].RecoveryPassword);
        Assert.DoesNotContain("W269N", env.Sink.AllText);
    }
}

public static class StartupTests
{
    public static void List_FiltersUnknownLocations()
    {
        var items = StartupItem.ListFromJson("""[{"location":"HKCU_Run","locationLabel":"x","name":"OneDrive","command":"\"C:\\x.exe\"","enabled":true},{"location":"Ailleurs","name":"Pirate"},{"location":"User_Folder","name":""}]""");
        Assert.Equal(1, items.Count);
        Assert.Equal("OneDrive", items[0].Name);
        Assert.Equal(1, StartupItem.ListFromJson("""{"location":"HKLM_Run","name":"Seul","enabled":false}""").Count);
    }

    public static async Task Set_PassesExactArguments()
    {
        using var env = new TestEnv();
        env.Processes.On(s => IsScript(s, "Startup.ps1"), 0, "@@RESULT|OK|NOREBOOT|« Spotify » désactivé au démarrage.");
        var item = new StartupItem { Location = "HKCU_Run", Name = "Spotify", Enabled = false };
        var r = await PcDiagnosticActions.RunStartupSet(env.Context(new ActionInputs { StartupItem = item }));
        Assert.Equal(ActionStatus.Reussi, r.Status);
        var call = env.Processes.Calls.Single(c => IsScript(c, "Startup.ps1"));
        Assert.True(call.Arguments.TakeLast(8).SequenceEqual(new[] { "-Mode", "set", "-Location", "HKCU_Run", "-Name", "Spotify", "-Enable", "0" }));
        var bad = new StartupItem { Location = "HKLM\\Ailleurs", Name = "x" };
        Assert.Equal(ActionStatus.Echec, (await PcDiagnosticActions.RunStartupSet(env.Context(new ActionInputs { StartupItem = bad }))).Status);
    }
}

public static class UpgradeTests
{
    public static Win11Info Info(bool win11, string version, int build, bool tpm2 = true, bool uefi = true, string? red = null) => new()
    {
        IsWindows11 = win11, DisplayVersion = version, Build = build, OsCaption = win11 ? "Windows 11 Famille" : "Windows 10 Famille",
        Uefi = uefi, SecureBootCapable = uefi, SecureBootEnabled = uefi, TpmPresent = true, TpmVersion = tpm2 ? "2.0" : "1.2",
        CpuName = "Intel Core i5-8250U", CpuCores = 4, CpuMhz = 1800, Cpu64 = true, RamGb = 7.8, SystemDriveGb = 237, SystemFreeGb = 80,
        Appraiser = red is null ? new() : new() { new AppraiserResult { Target = "GE24H2", UpgEx = "Red", RedReason = red } },
    };

    public static void Versions_AndPaths()
    {
        Assert.Equal(232, UpgradeActions.VersionRank("23H2"));
        Assert.Equal(262, UpgradeActions.VersionRank("26h2"));
        Assert.Null(UpgradeActions.VersionRank("2009"));
        Assert.Contains("mise à jour de fonctionnalités complète", UpgradeActions.DescribePath(Info(true, "23H2", 22631), "26H2"));
        Assert.Contains("package d'activation", UpgradeActions.DescribePath(Info(true, "25H2", 26200), "26H2"));
        Assert.Contains("déjà", UpgradeActions.DescribePath(Info(true, "26H2", 26300), "26H2"));
        Assert.Contains("Windows 10 → Windows 11", UpgradeActions.DescribePath(Info(false, "22H2", 19045), "26H2"));
        Assert.True(UpgradeActions.IsUpToDate(Info(true, "26H2", 26300), "26H2"));
    }

    public static void Evaluate_DetectsBlockers()
    {
        Assert.True(UpgradeActions.Evaluate(Info(false, "22H2", 19045), "26H2").Compatible);
        Assert.False(UpgradeActions.Evaluate(Info(false, "22H2", 19045, tpm2: false), "26H2").Compatible);
        Assert.False(UpgradeActions.Evaluate(Info(false, "22H2", 19045, uefi: false), "26H2").Compatible);
        var cpu = UpgradeActions.Evaluate(Info(false, "22H2", 19045, red: "CpuFms"), "26H2");
        Assert.False(cpu.Compatible);
        Assert.Contains("processeur non pris en charge", string.Join(" ", cpu.Checks.Select(c => c.Detail)));
        // Un PC déjà sous Windows 11 reste « compatible » (mise à jour de version) même si l'évaluation est rouge.
        Assert.True(UpgradeActions.Evaluate(Info(true, "23H2", 22631, red: "CpuFms"), "26H2").Compatible);
    }

    private static string Json(Win11Info i) => "@@JSON|" + System.Text.Json.JsonSerializer.Serialize(i, JsonStore.Options).ReplaceLineEndings(" ");

    public static async Task Upgrade_RefusesIncompatiblePc_WithoutTouchingPolicy()
    {
        using var env = new TestEnv();
        env.Processes.On(s => IsScript(s, "Win11Check.ps1"), 0, Json(Info(false, "22H2", 19045, tpm2: false)));
        var r = await UpgradeActions.RunUpgrade(env.Context());
        Assert.Equal(ActionStatus.Echec, r.Status);
        Assert.Contains("ne contourne pas", r.Message);
        Assert.False(env.Processes.CallsTo("reg.exe").Any(c => c.Arguments[0] == "add"));
    }

    public static async Task Upgrade_SetsTargetPolicy_ThenRunsWindowsUpdate()
    {
        using var env = new TestEnv();
        env.Settings.Windows.TargetVersion = "26H2";
        env.Processes.On(s => IsScript(s, "Win11Check.ps1"), 0, Json(Info(true, "23H2", 22631)));
        env.Processes.On(s => IsTool(s, "reg.exe") && s.Arguments[0] == "query", 1); // aucune stratégie existante
        env.Processes.On(s => IsScript(s, "WindowsUpdate.ps1"), 0, "@@RESULT|OK|REBOOT|1 mise(s) à jour installée(s).");
        var r = await UpgradeActions.RunUpgrade(env.Context());
        Assert.Equal(ActionStatus.Reussi, r.Status);
        Assert.True(r.RebootRequired);
        var adds = env.Processes.CallsTo("reg.exe").Where(c => c.Arguments[0] == "add").ToList();
        Assert.True(adds.Any(c => c.Arguments.Contains("TargetReleaseVersionInfo") && c.Arguments.Contains("26H2")));
        Assert.True(adds.Any(c => c.Arguments.Contains("ProductVersion") && c.Arguments.Contains("Windows 11")));
        Assert.True(adds.All(c => c.Arguments[1] == UpgradeActions.PolicyKey));
        // Aucune clé de contournement des exigences matérielles.
        Assert.False(env.Processes.Calls.Any(c => c.Arguments.Any(a => a.Contains("AllowUpgradesWithUnsupportedTPMOrCPU") || a.Contains("LabConfig"))));

        // Retirer la cible : sans valeurs d'origine, les trois valeurs sont supprimées.
        env.Processes.On(s => IsTool(s, "reg.exe") && s.Arguments[0] == "query", 0, "    X    REG_SZ    y");
        var undo = await UpgradeActions.RemoveTarget(env.Context());
        Assert.Equal(ActionStatus.Reussi, undo.Status);
        Assert.Equal(3, env.Processes.CallsTo("reg.exe").Count(c => c.Arguments[0] == "delete"));
    }

    public static async Task Upgrade_AlreadyUpToDate_DoesNothing()
    {
        using var env = new TestEnv();
        env.Processes.On(s => IsScript(s, "Win11Check.ps1"), 0, Json(Info(true, "26H2", 26300)));
        var r = await UpgradeActions.RunUpgrade(env.Context());
        Assert.Equal(ActionStatus.Reussi, r.Status);
        Assert.False(env.Processes.Calls.Any(c => IsScript(c, "WindowsUpdate.ps1")));
    }
}

public static class OptimizationTests
{
    public static async Task Optimize_RefusedInLabMode()
    {
        using var env = new TestEnv();
        new State.StateStore(env.Paths).SaveLab(new State.LabSnapshot { MachineName = "PC-TEST" });
        var r = await OptimizationActions.RunOptimize(env.Context());
        Assert.Equal(ActionStatus.Echec, r.Status);
        Assert.Contains("Mode labo", r.Message);
        Assert.False(env.Processes.CallsTo("defrag.exe").Any());
    }

    public static async Task Optimize_RefusesWornHdd_AndRunsDefragOtherwise()
    {
        using var env = new TestEnv();
        env.Processes.On(s => IsScript(s, "Disks.ps1"), 0, "@@JSON|" + """[{"number":1,"friendlyName":"WDC","sizeGb":931.5,"serialNumber":"WD-WCC6Y0ABCDEF","isSystem":true,"isBoot":true}]""");
        SmartSamples.InstallSmartctl(env);
        env.Processes.On(s => IsTool(s, "smartctl.exe") && s.Arguments.Contains("--scan-open"), 0, """{"devices":[{"name":"/dev/sdb","type":"sat"}]}""");
        env.Processes.On(s => IsTool(s, "smartctl.exe") && s.Arguments.Contains("/dev/sdb"), 0, SmartSamples.Hdd(4, 0).ReplaceLineEndings(" "));
        Assert.Equal(ActionStatus.Echec, (await OptimizationActions.RunOptimize(env.Context())).Status);

        env.Processes.On(s => IsTool(s, "smartctl.exe") && s.Arguments.Contains("/dev/sdb"), 0, SmartSamples.Hdd(0, 0, reallocValue: 200).ReplaceLineEndings(" "));
        var ok = await OptimizationActions.RunOptimize(env.Context());
        Assert.Equal(ActionStatus.Reussi, ok.Status);
        var call = env.Processes.CallsTo("defrag.exe").Single();
        Assert.True(call.Arguments.Contains("/O"));
    }
}

public static class OfficeV2Tests
{
    public static void Defaults_StartWithMicrosoft365_WithoutKey()
    {
        var s = AppSettings.CreateDefault();
        Assert.Equal("O365HomePremRetail", s.Office.Products[0].ProductId);
        Assert.False(s.Office.Products[0].KeyNeeded);
        Assert.True(s.Office.Products[0].IsSubscription);
        Assert.True(s.Office.Products.Single(p => p.ProductId == "ProPlus2024Volume").KeyNeeded);
        // Sans indication, une édition « Volume » demande une clé.
        Assert.True(new OfficeProduct { Label = "x", ProductId = "ProPlus2021Volume", Channel = "PerpetualVL2021" }.KeyNeeded);
        Assert.False(new OfficeProduct { Label = "x", ProductId = "ProPlus2021Retail", Channel = "Current" }.KeyNeeded);
    }

    public static void Migrate_V1Settings()
    {
        var v1 = new AppSettings
        {
            Office = new OfficeSettings { Products = { new OfficeProduct { Label = "LTSC", ProductId = "ProPlus2024Volume", Channel = "PerpetualVL2024" } } },
        };
        Assert.True(v1.Migrate());
        Assert.Equal(AppSettings.CurrentVersion, v1.Version);
        Assert.Equal("O365HomePremRetail", v1.Office.Products[0].ProductId);
        Assert.Equal(5, v1.Office.Products.Count);
        Assert.Equal("26H2", v1.Windows.TargetVersion);
        Assert.False(v1.Migrate());

        // V2 → V3 : Firefox anglais remplacé par la version française, logiciels personnalisés intacts.
        var v2 = new AppSettings { Version = 2 };
        v2.Software.Clear();
        v2.Software.Add(new SoftwareItem { Name = "Mozilla Firefox", WingetId = "Mozilla.Firefox", Default = true });
        v2.Software.Add(new SoftwareItem { Name = "Notepad++", WingetId = "Notepad++.Notepad++" });
        Assert.True(v2.Migrate());
        Assert.Equal("Mozilla.Firefox.fr", v2.Software[0].WingetId);
        Assert.Equal("Mozilla Firefox (français)", v2.Software[0].Name);
        Assert.True(v2.Software[0].Default);
        Assert.Equal("Notepad++.Notepad++", v2.Software[1].WingetId);
    }

    public static async Task Microsoft365_InstallsWithoutKey()
    {
        using var env = new TestEnv();
        var setup = env.Paths.Resolve(env.Settings.Office.SetupPath);
        Directory.CreateDirectory(Path.GetDirectoryName(setup)!);
        File.WriteAllText(setup, "x");
        var r = await PreparationActions.RunOffice(env.Context(new ActionInputs { Office = new OfficeRequest { ProductIndex = 0, ActivateOnly = false } }));
        Assert.Equal(ActionStatus.Reussi, r.Status);
        Assert.Contains("compte Microsoft", r.Message);
        Assert.False(env.Processes.Calls.Any(c => IsScript(c, "OfficeActivate.ps1")));
        Assert.True(env.Processes.Calls.Any(c => c.Arguments.Contains("/configure")));
    }

    public static async Task VolumeEdition_StillRequiresKey()
    {
        using var env = new TestEnv();
        int idx = env.Settings.Office.Products.FindIndex(p => p.KeyNeeded);
        var r = await PreparationActions.RunOffice(env.Context(new ActionInputs { Office = new OfficeRequest { ProductIndex = idx, ActivateOnly = false } }));
        Assert.Equal(ActionStatus.Echec, r.Status);
        Assert.Contains("clé", r.Message);
        Assert.Equal(0, env.Processes.Calls.Count);
    }

    public static void Catalog_V2_IsValid()
    {
        var all = ActionCatalog.CreateAll();
        Assert.Equal(0, ActionCatalog.Validate(all).Count);
        foreach (var id in new[] { DiskActions.SmartId, DiskActions.QuickScanId, DiskActions.FullScanId, DiskActions.RescueId, BenchActions.CpuId, BenchActions.DiskId,
                     PcDiagnosticActions.FullDiagnosticId, PcDiagnosticActions.OemKeyId, UpgradeActions.UpgradeId, UpgradeActions.CheckId, OptimizationActions.FastStartupId })
            Assert.True(all.Any(a => a.Id == id), $"Action absente : {id}");
        // Les analyses de récupération sont en lecture seule.
        Assert.True(all.Where(a => a.Id is DiskActions.SmartId or DiskActions.QuickScanId or DiskActions.FullScanId).All(a => a.Risk == RiskLevel.SansRisque));
    }
}

public static class FrenchTextTests
{
    public static void SensorNames_AreTranslated()
    {
        Assert.Equal("Processeur (boîtier)", SensorNames.French("CPU Package"));
        Assert.Equal("Cœur 3", SensorNames.French("CPU Core #3"));
        Assert.Equal("Cœur 2 (marge avant TjMax)", SensorNames.French("CPU Core #2 Distance to TjMax"));
        Assert.Equal("Ventilateur 2", SensorNames.French("Fan #2"));
        Assert.Equal("GPU (point chaud)", SensorNames.French("GPU Hot Spot"));
        Assert.Equal("Mémoire utilisée", SensorNames.French("Memory Used"));
        Assert.Equal("Usure", SensorNames.French("Degradation Level"));
        Assert.Equal("Nom inconnu", SensorNames.French("Nom inconnu"));
    }

    public static void OfficeAndWindows_AreFrench()
    {
        var s = AppSettings.CreateDefault();
        Assert.Equal("fr-fr", s.Office.Language);
        Assert.Contains("fr-fr", UpgradeActions.DownloadPage);
        Assert.Equal("Mozilla.Firefox.fr", s.Software[0].WingetId);
        Assert.True(PreparationActions.WingetInstallArgs("VideoLAN.VLC").Contains("fr-FR"));
        Assert.False(PreparationActions.WingetInstallArgs("VideoLAN.VLC", null).Contains("--locale"));
    }
}
