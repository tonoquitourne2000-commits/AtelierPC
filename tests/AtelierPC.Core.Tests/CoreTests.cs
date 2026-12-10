using System.Runtime.InteropServices;
using AtelierPC.Core.Actions;
using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Info;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;

namespace AtelierPC.Core.Tests;

public static class LoggingTests
{
    public static void Redactor_MasksProductKeys()
    {
        var text = Redactor.Apply("Clé ABCDE-12345-FGHIJ-67890-KLMNO refusée");
        Assert.DoesNotContain("ABCDE-12345", text);
        Assert.Contains(Redactor.Mask, text);
    }

    public static void Redactor_MasksRegisteredSecretWithoutDashes()
    {
        Redactor.RegisterSecret("QWERT-YUIOP-ASDFG-HJKLZ-XCVBN");
        var text = Redactor.Apply("erreur pour QWERTYUIOPASDFGHJKLZXCVBN (code 0xC004F050)");
        Assert.DoesNotContain("QWERTYUIOP", text);
        Assert.Contains("0xC004F050", text);
    }

    public static void Redactor_MasksBitLockerRecoveryPasswords()
    {
        var text = Redactor.Apply("Mot de passe : 123456-234567-345678-456789-567890-678901-789012-890123");
        Assert.DoesNotContain("123456-234567", text);
    }

    public static void Redactor_LeavesNormalTextAlone()
    {
        const string s = "winget install --id Mozilla.Firefox --exact (code 0x8A150061)";
        Assert.Equal(s, Redactor.Apply(s));
    }

    public static void LogEntry_RoundTrip()
    {
        var e = new LogEntry(new DateTime(2026, 12, 4, 14, 32, 5), "Alex", LogLevel.End, "Réparer Windows", "[Réussi] Terminé | ok");
        var parsed = Assert.NotNull(LogEntry.TryParse(e.ToFileLine()));
        Assert.Equal(e.Time, parsed.Time);
        Assert.Equal("Alex", parsed.Technician);
        Assert.Equal(LogLevel.End, parsed.Level);
        Assert.Equal("Réparer Windows", parsed.Action);
        Assert.Equal("[Réussi] Terminé | ok", parsed.Message);
        Assert.Equal(ActionStatus.Reussi, LogEntry.ParseEndStatus(parsed.Message));
    }

    public static void LogEntry_SanitizesSeparatorsAndNewlines()
    {
        var e = new LogEntry(DateTime.Now, "A|lex", LogLevel.Info, "Act|ion", "ligne 1\nligne 2");
        var line = e.ToFileLine();
        Assert.False(line.Contains('\n'));
        var parsed = Assert.NotNull(LogEntry.TryParse(line));
        Assert.Equal("A/lex", parsed.Technician);
        Assert.Equal("Act/ion", parsed.Action);
    }

    public static void Logger_RedactsBeforeSinks()
    {
        var sink = new MemorySink();
        var logger = new AppLogger { Technician = "T" };
        logger.AddSink(sink);
        logger.Write(LogLevel.Info, "Office", "clé ZZZZZ-11111-YYYYY-22222-XXXXX");
        Assert.DoesNotContain("ZZZZZ-11111", sink.AllText);
    }

    public static void History_ReadsRecentEndEntriesForThisMachine()
    {
        using var env = new TestEnv();
        var day = new DateTime(2026, 12, 4);
        var sink = new FileLogSink(env.Paths.LogsDir, "PC-TEST", day);
        sink.Write(new LogEntry(day.AddHours(10), "Alex", LogLevel.Start, "Nettoyer Windows", "Début"));
        sink.Write(new LogEntry(day.AddHours(10.5), "Alex", LogLevel.End, "Nettoyer Windows", "[Réussi] 1 Go libéré."));
        sink.Write(new LogEntry(day.AddHours(11), "Alex", LogLevel.End, "Windows Update", "[Échec] Pas de réseau."));
        new FileLogSink(env.Paths.LogsDir, "AUTRE-PC", day).Write(new LogEntry(day, "Alex", LogLevel.End, "X", "[Réussi] autre"));

        var recent = LogHistory.ReadRecent(env.Paths.LogsDir, "PC-TEST", 10);
        Assert.Equal(2, recent.Count);
        Assert.Equal("Windows Update", recent[0].Action);
        Assert.Equal(ActionStatus.Echec, recent[0].Status);
        Assert.Equal("Pas de réseau.", recent[0].Message);
        Assert.Equal(1, LogHistory.ReadRecent(env.Paths.LogsDir, "PC-TEST", 1).Count);
        Assert.Equal(2, LogHistory.ListFiles(env.Paths.LogsDir).Count);
    }

    public static void SafeName_RemovesForbiddenCharacters() => Assert.Equal("PC_DE_L_ATELIER", FileLogSink.SafeName("PC DE L'ATELIER"));
}

public static class ConfigTests
{
    public static void Defaults_AreValid()
    {
        var s = AppSettings.CreateDefault();
        Assert.Equal(0, s.Normalize().Count);
        Assert.Equal(3, s.Software.Count);
        Assert.True(s.Office.Products.Count >= 2);
    }

    public static void Normalize_DropsInvalidAndDuplicateSoftware()
    {
        var s = AppSettings.CreateDefault();
        s.Software.Add(new SoftwareItem { Name = "Doublon", WingetId = "mozilla.firefox.FR" });
        s.Software.Add(new SoftwareItem { Name = "Injection", WingetId = "Mozilla.Firefox & calc" });
        s.Software.Add(new SoftwareItem { Name = "", WingetId = "Vide.Nom" });
        var problems = s.Normalize();
        Assert.Equal(3, s.Software.Count);
        Assert.Equal(1, problems.Count);
    }

    public static void Normalize_FixesOfficeValues()
    {
        var s = AppSettings.CreateDefault();
        s.Office.Architecture = "128";
        s.Office.Language = "fr\"><evil";
        s.Office.Products.Add(new OfficeProduct { Label = "Mauvais", ProductId = "Pro\"Plus", Channel = "X" });
        s.Normalize();
        Assert.Equal("64", s.Office.Architecture);
        Assert.Equal("fr-fr", s.Office.Language);
        Assert.Equal(AppSettings.DefaultOfficeProducts().Count, s.Office.Products.Count);
    }

    public static void WingetIds()
    {
        Assert.True(AppSettings.IsValidWingetId("Notepad++.Notepad++"));
        Assert.True(AppSettings.IsValidWingetId("7zip.7zip"));
        Assert.False(AppSettings.IsValidWingetId("a b"));
        Assert.False(AppSettings.IsValidWingetId("x;rm"));
        Assert.False(AppSettings.IsValidWingetId(null));
    }

    public static void JsonStore_RoundTripAndCorruptFile()
    {
        using var env = new TestEnv();
        var path = Path.Combine(env.Root, "settings.json");
        var created = JsonStore.Load(path, AppSettings.CreateDefault);
        Assert.True(created.Created);
        JsonStore.Save(path, created.Value);
        var reloaded = JsonStore.Load(path, AppSettings.CreateDefault);
        Assert.Null(reloaded.Error);
        Assert.Equal("Mozilla.Firefox.fr", reloaded.Value.Software[0].WingetId);
        Assert.Contains("\"wingetId\"", File.ReadAllText(path));

        File.WriteAllText(path, "{ pas du json");
        var broken = JsonStore.Load(path, AppSettings.CreateDefault);
        Assert.NotNull(broken.Error);
        Assert.Equal(3, broken.Value.Software.Count);
    }

    public static void PackagedSettingsFile_IsValid()
    {
        var path = Path.Combine(FileTests.FindRepoRoot(), "package", "config", "settings.json");
        var r = JsonStore.Load(path, () => new AppSettings());
        Assert.Null(r.Error);
        Assert.Equal(0, r.Value.Normalize().Count);
        Assert.Equal(3, r.Value.Software.Count);
        Assert.Equal("FH Informatique 54", r.Value.Brand.Company);
        Assert.True(r.Value.Office.Products.Count >= 2);
        Assert.Equal(AppSettings.CurrentVersion, r.Value.Version);
        Assert.False(r.Value.Migrate());
        Assert.Equal("O365HomePremRetail", r.Value.Office.Products[0].ProductId);
        Assert.Equal("26H2", r.Value.Windows.TargetVersion);
    }

    public static void Preferences_Normalize()
    {
        var p = new Preferences { Technicians = { " Alex ", "alex", "", "Bob|Martin", new string('x', 60) }, LastTechnician = "Inconnu" };
        p.Normalize();
        Assert.Equal(3, p.Technicians.Count);
        Assert.Equal("Alex", p.Technicians[0]);
        Assert.Equal("BobMartin", p.Technicians[1]);
        Assert.Equal(40, p.Technicians[2].Length);
        Assert.Null(p.LastTechnician);
    }

    public static void KitPaths_FallsBackWhenKeyIsNotWritable()
    {
        using var env = new TestEnv();
        // Un fichier à la place du dossier : impossible d'y écrire.
        var blocked = Path.Combine(env.Root, "bloque");
        File.WriteAllText(blocked, "x");
        var fallback = Path.Combine(env.Root, "repli");
        var paths = new KitPaths(blocked, fallback);
        Assert.False(paths.DataOnKey);
        Assert.Equal(Path.GetFullPath(fallback), paths.DataRoot);
        Assert.True(Directory.Exists(fallback));
    }

    public static void KitPaths_ResolveRelativeToKey()
    {
        using var env = new TestEnv();
        Assert.Equal(Path.Combine(env.Paths.Root, "OfficeODT", "setup.exe"), env.Paths.Resolve(Path.Combine("OfficeODT", "setup.exe")));
        Assert.True(env.Paths.DataOnKey);
    }
}

public static class InfoTests
{
    public static void SystemSnapshot_FromJson()
    {
        var s = Assert.NotNull(SystemSnapshot.FromJson("""
            {"computerName":"PC-1","osCaption":"Microsoft Windows 11 Professionnel","ramGb":15.7,"bitLockerProtection":1,
             "systemDriveSizeGb":475.5,"systemDriveFreeGb":190.2,"lastUpdate":"2026-11-02","currentUser":"PC-1\\Admin","explorerUser":"PC-1\\Client","isWindows11":true}
            """));
        Assert.Equal("PC-1", s.ComputerName);
        Assert.Equal(15.7, s.RamGb);
        Assert.Equal(40.0, s.SystemDriveFreePercent);
        Assert.Equal(32, s.DaysSinceLastUpdate(new DateTime(2026, 12, 4)));
        Assert.True(s.RunsAsDifferentUser);
    }

    public static void SystemSnapshot_SameUser_AndBadJson()
    {
        var s = Assert.NotNull(SystemSnapshot.FromJson("{\"currentUser\":\"PC\\\\Alex\",\"explorerUser\":\"pc\\\\alex\"}"));
        Assert.False(s.RunsAsDifferentUser);
        Assert.Null(SystemSnapshot.FromJson("pas du json"));
    }

    public static void Disks_SingleObjectAndArray()
    {
        var one = DiskInfo.ListFromJson("{\"number\":1,\"friendlyName\":\"WD\",\"sizeGb\":931.4,\"busType\":\"USB\",\"isSystem\":false}");
        Assert.Equal(1, one.Count);
        Assert.Equal("Disque 1 · WD · 931 Go (USB)", one[0].Describe());
        var two = DiskInfo.ListFromJson("[{\"number\":0,\"isBoot\":true},{\"number\":2,\"sizeGb\":2000}]");
        Assert.True(two[0].IsProtectedSystemDisk);
        Assert.Equal("2 To", DiskInfo.FormatSize(2000));
        Assert.Equal(0, DiskInfo.ListFromJson("").Count);
        Assert.Equal(0, DiskInfo.ListFromJson("{cassé").Count);
    }

    public static void RecoveryKeys_FromJson()
    {
        var k = RecoveryKeyInfo.ListFromJson("{\"mountPoint\":\"C:\",\"keyProtectorId\":\"{ABC}\",\"recoveryPassword\":\"111111-222222\"}");
        Assert.Equal("C:", k[0].MountPoint);
    }
}

public static class FileTests
{
    public static void TempCleaner_DeletesContentButKeepsRootAndExclusions()
    {
        using var env = new TestEnv();
        var temp = Path.Combine(env.Root, "Temp");
        var keep = Path.Combine(temp, "AtelierPC_scripts");
        Directory.CreateDirectory(Path.Combine(temp, "sous", "dossier"));
        Directory.CreateDirectory(keep);
        File.WriteAllText(Path.Combine(temp, "a.tmp"), new string('x', 1000));
        File.WriteAllText(Path.Combine(temp, "sous", "dossier", "b.tmp"), "yy");
        File.WriteAllText(Path.Combine(keep, "script.ps1"), "zz");

        var r = TempCleaner.Clean(temp, simulate: false, CancellationToken.None, new[] { keep });
        Assert.Equal(2, r.DeletedFiles);
        Assert.Equal(1002L, r.FreedBytes);
        Assert.True(Directory.Exists(temp));
        Assert.False(Directory.Exists(Path.Combine(temp, "sous")));
        Assert.True(File.Exists(Path.Combine(keep, "script.ps1")));
    }

    public static void TempCleaner_SimulationDeletesNothing()
    {
        using var env = new TestEnv();
        var temp = Path.Combine(env.Root, "Temp");
        Directory.CreateDirectory(temp);
        File.WriteAllText(Path.Combine(temp, "a.tmp"), "abc");
        var r = TempCleaner.Clean(temp, simulate: true, CancellationToken.None);
        Assert.Equal(1, r.DeletedFiles);
        Assert.True(File.Exists(Path.Combine(temp, "a.tmp")));
    }

    public static void TempCleaner_NeverFollowsLinks()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return; // liens symboliques : droits spéciaux sous Windows
        using var env = new TestEnv();
        var temp = Path.Combine(env.Root, "Temp");
        var outside = Path.Combine(env.Root, "Documents");
        Directory.CreateDirectory(temp);
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Combine(outside, "precieux.docx"), "ne pas supprimer");
        Directory.CreateSymbolicLink(Path.Combine(temp, "lien"), outside);
        TempCleaner.Clean(temp, simulate: false, CancellationToken.None);
        Assert.True(File.Exists(Path.Combine(outside, "precieux.docx")), "Le cleaner a suivi un lien vers l'extérieur !");
    }

    public static void EmbeddedScripts_ArePresentAndUtf8Aware()
    {
        var names = ScriptHost.EmbeddedScriptNames();
        foreach (var expected in new[] { "SystemInfo.ps1", "Disks.ps1", "WindowsUpdate.ps1", "OfficeActivate.ps1", "DiagnosticReport.ps1",
                     "DiskHealth.ps1", "NetworkTest.ps1", "BitLockerKeys.ps1", "RestartExplorer.ps1", "EmptyRecycleBin.ps1", "RecentErrors.ps1" })
        {
            Assert.True(names.Contains(expected), $"Script manquant : {expected}");
            var text = ScriptHost.ReadEmbeddedScript(expected);
            Assert.Contains("[Console]::OutputEncoding", text);
        }
    }

    public static void EveryScriptUsedInCodeIsEmbedded()
    {
        var root = FindRepoRoot();
        var used = Directory.EnumerateFiles(Path.Combine(root, "src", "AtelierPC.Core"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), "RunScript\\(\"([A-Za-z]+\\.ps1)\"").Select(m => m.Groups[1].Value))
            .Distinct().ToList();
        Assert.True(used.Count >= 10, "Détection des scripts utilisés incomplète.");
        var embedded = ScriptHost.EmbeddedScriptNames();
        foreach (var s in used) Assert.True(embedded.Contains(s), $"Script utilisé mais non embarqué : {s}");
    }

    public static void ScriptHost_ExtractsWithBomAndCleansUp()
    {
        using var env = new TestEnv();
        string dir;
        using (var host = new ScriptHost(env.Root))
        {
            dir = host.Directory;
            var bytes = File.ReadAllBytes(host.GetScriptPath("WindowsUpdate.ps1"));
            Assert.True(bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "BOM UTF-8 absent : PowerShell 5.1 lirait mal les accents.");
            Assert.Throws<FileNotFoundException>(() => host.GetScriptPath("Inconnu.ps1"));
        }
        Assert.False(Directory.Exists(dir));
    }

    internal static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AtelierPC.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Racine du dépôt introuvable.");
    }
}

public static class ProcessRunnerTests
{
    // Ces tests lancent de vrais processus ; ils utilisent /bin/sh, donc seulement hors Windows.
    private static bool Skip => RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || !File.Exists("/bin/sh");

    public static async Task Real_SplitsOnCarriageReturnsAndReturnsExitCode()
    {
        if (Skip) return;
        var lines = new List<string>();
        var o = await new ProcessRunner().RunAsync(
            new ProcessSpec("/bin/sh", new[] { "-c", "printf '10%%\\r20%%\\rFini\\n'; echo erreur 1>&2; exit 3" }) { Encoding = OutputEncoding.Utf8 },
            lines.Add, CancellationToken.None);
        Assert.Equal(3, o.ExitCode);
        Assert.True(lines.Contains("10%") && lines.Contains("20%") && lines.Contains("Fini") && lines.Contains("erreur"), string.Join(",", lines));
    }

    public static async Task Real_SendsSecretOnStdinNotArguments()
    {
        if (Skip) return;
        var spec = new ProcessSpec("/bin/sh", new[] { "-c", "read k; echo \"recu:${#k}\"" }) { Encoding = OutputEncoding.Utf8, SecretStdin = "SECRET-12345" };
        var o = await new ProcessRunner().RunAsync(spec, null, CancellationToken.None);
        Assert.Equal("recu:12", o.Lines.Single());
        Assert.DoesNotContain("SECRET", spec.DisplayCommand);
    }

    public static async Task Real_TimeoutKillsProcess()
    {
        if (Skip) return;
        var o = await new ProcessRunner().RunAsync(new ProcessSpec("/bin/sh", new[] { "-c", "sleep 30" }) { Timeout = TimeSpan.FromMilliseconds(300) }, null, CancellationToken.None);
        Assert.True(o.TimedOut);
    }

    public static async Task Real_CancellationThrows()
    {
        if (Skip) return;
        using var cts = new CancellationTokenSource(300);
        try
        {
            await new ProcessRunner().RunAsync(new ProcessSpec("/bin/sh", new[] { "-c", "sleep 30" }), null, cts.Token);
        }
        catch (OperationCanceledException) { return; }
        throw new AssertException("Annulation attendue.");
    }

    public static async Task Real_MissingExecutable_GivesClearError()
    {
        try
        {
            await new ProcessRunner().RunAsync(new ProcessSpec("/inexistant/outil.exe", Array.Empty<string>()), null, CancellationToken.None);
        }
        catch (InvalidOperationException ex) { Assert.Contains("outil.exe", ex.Message); return; }
        throw new AssertException("Erreur attendue.");
    }
}
