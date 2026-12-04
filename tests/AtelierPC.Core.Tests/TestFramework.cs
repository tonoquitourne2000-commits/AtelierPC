using System.Diagnostics;
using System.Reflection;
using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Logging;

namespace AtelierPC.Core.Tests;

public sealed class AssertException(string message) : Exception(message);

public static class Assert
{
    public static void True(bool condition, string? message = null)
    {
        if (!condition) throw new AssertException(message ?? "Condition attendue vraie.");
    }

    public static void False(bool condition, string? message = null) => True(!condition, message ?? "Condition attendue fausse.");

    public static void Equal<T>(T expected, T actual, string? message = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new AssertException($"{message ?? "Valeurs différentes"} : attendu <{expected}>, obtenu <{actual}>.");
    }

    public static void Null(object? value, string? message = null) => True(value is null, message ?? $"Attendu null, obtenu <{value}>.");

    public static T NotNull<T>(T? value, string? message = null) where T : class
    {
        if (value is null) throw new AssertException(message ?? "Valeur null inattendue.");
        return value;
    }

    public static void Contains(string expected, string actual) =>
        True(actual.Contains(expected, StringComparison.Ordinal), $"« {actual} » ne contient pas « {expected} ».");

    public static void DoesNotContain(string unexpected, string actual) =>
        True(!actual.Contains(unexpected, StringComparison.OrdinalIgnoreCase), $"« {actual} » contient « {unexpected} ».");

    public static void Throws<TException>(Action action) where TException : Exception
    {
        try { action(); }
        catch (TException) { return; }
        catch (Exception ex) { throw new AssertException($"Exception {typeof(TException).Name} attendue, obtenu {ex.GetType().Name}."); }
        throw new AssertException($"Exception {typeof(TException).Name} attendue, aucune levée.");
    }
}

/// <summary>Découvre les méthodes publiques statiques des classes « …Tests » et les exécute.</summary>
public static class TestRunner
{
    public static async Task<int> RunAll()
    {
        var tests = typeof(TestRunner).Assembly.GetTypes()
            .Where(t => t.IsClass && t.Name.EndsWith("Tests", StringComparison.Ordinal))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static).Select(m => (Type: t, Method: m)))
            .Where(x => x.Method.GetParameters().Length == 0 && (x.Method.ReturnType == typeof(void) || x.Method.ReturnType == typeof(Task)))
            .OrderBy(x => x.Type.Name).ThenBy(x => x.Method.Name)
            .ToList();

        int passed = 0, failed = 0;
        var sw = Stopwatch.StartNew();
        foreach (var (type, method) in tests)
        {
            string name = $"{type.Name}.{method.Name}";
            try
            {
                var r = method.Invoke(null, null);
                if (r is Task task) await task;
                passed++;
                Console.WriteLine($"  OK    {name}");
            }
            catch (Exception ex)
            {
                var inner = ex is TargetInvocationException { InnerException: { } ie } ? ie : ex;
                failed++;
                Console.WriteLine($"  ÉCHEC {name}\n        {inner.GetType().Name} : {inner.Message}");
                if (inner is not AssertException) Console.WriteLine(inner.StackTrace);
            }
        }
        Console.WriteLine($"\n{passed} réussi(s), {failed} échec(s) sur {tests.Count} tests en {sw.Elapsed.TotalSeconds:0.0} s.");
        return failed == 0 ? 0 : 1;
    }
}

public static class Program
{
    public static Task<int> Main() => TestRunner.RunAll();
}

// --- Doublures ----------------------------------------------------------------

/// <summary>Exécuteur de processus simulé : chaque appel est enregistré et reçoit une réponse programmée.</summary>
public sealed class FakeProcessRunner : IProcessRunner
{
    public List<ProcessSpec> Calls { get; } = new();
    private readonly List<(Func<ProcessSpec, bool> Match, Func<ProcessSpec, ProcessOutcome> Reply)> _rules = new();

    public FakeProcessRunner On(Func<ProcessSpec, bool> match, int exitCode, params string[] lines)
    {
        _rules.Add((match, _ => new ProcessOutcome(exitCode, lines)));
        return this;
    }

    public FakeProcessRunner On(Func<ProcessSpec, bool> match, Func<ProcessSpec, ProcessOutcome> reply)
    {
        _rules.Add((match, reply));
        return this;
    }

    public Task<ProcessOutcome> RunAsync(ProcessSpec spec, Action<string>? onLine, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (Calls) Calls.Add(spec);
        // Dernière règle correspondante prioritaire.
        for (int i = _rules.Count - 1; i >= 0; i--)
        {
            if (!_rules[i].Match(spec)) continue;
            var outcome = _rules[i].Reply(spec);
            foreach (var l in outcome.Lines) onLine?.Invoke(l);
            return Task.FromResult(outcome);
        }
        return Task.FromResult(new ProcessOutcome(0, Array.Empty<string>()));
    }

    public static bool IsTool(ProcessSpec s, string exe) => Path.GetFileName(s.FileName.Replace('\\', '/')).Equals(exe, StringComparison.OrdinalIgnoreCase);

    public static bool IsScript(ProcessSpec s, string script) =>
        s.Arguments.Any(a => a.Replace('\\', '/').EndsWith("/" + script, StringComparison.OrdinalIgnoreCase) || a.Equals(script, StringComparison.OrdinalIgnoreCase));

    public static bool ArgsAre(ProcessSpec s, params string[] args) => s.Arguments.SequenceEqual(args);

    public IEnumerable<ProcessSpec> CallsTo(string exe) => Calls.Where(c => IsTool(c, exe));
}

public sealed class FakeScriptHost : IScriptHost
{
    public string PowerShellPath => "powershell.exe";
    public string Directory { get; } = Path.Combine(Path.GetTempPath(), "atelierpc-tests-scripts");
    public string GetScriptPath(string scriptName) => Path.Combine(Directory, scriptName);
}

public sealed class FakeTools(string windowsDir) : ISystemTools
{
    public string? Winget { get; set; } = "winget.exe";
    public string? Defender { get; set; } = "MpCmdRun.exe";
    public string Sys32(string exe) => exe;
    public string WindowsDir { get; } = windowsDir;
    /// <summary>Jamais le vrai dossier temporaire : les tests de nettoyage le videraient.</summary>
    public string TempDir { get; } = Path.Combine(Path.GetDirectoryName(windowsDir)!, "UserTemp");
    public string? FindWinget() => Winget;
    public string? FindDefenderCli() => Defender;
}

public sealed class MemorySink : ILogSink
{
    public List<LogEntry> Entries { get; } = new();
    public void Write(LogEntry entry) { lock (Entries) Entries.Add(entry); }
    public string AllText => string.Join("\n", Entries.Select(e => e.ToFileLine()));
}

/// <summary>Environnement de test complet : dossier temporaire, faux processus, journal en mémoire.</summary>
public sealed class TestEnv : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "atelierpc-tests-" + Guid.NewGuid().ToString("N")[..8]);
    public string WindowsDir => Path.Combine(Root, "Windows");
    public FakeProcessRunner Processes { get; } = new();
    public FakeScriptHost Scripts { get; } = new();
    public MemorySink Sink { get; } = new();
    public AppLogger Logger { get; } = new() { Technician = "Testeur" };
    public KitPaths Paths { get; }
    public AppSettings Settings { get; } = AppSettings.CreateDefault();
    public FakeTools Tools { get; }
    public bool Simulation { get; set; }

    public TestEnv()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(WindowsDir);
        Paths = new KitPaths(Path.Combine(Root, "Cle"));
        Tools = new FakeTools(WindowsDir);
        Logger.AddSink(Sink);
    }

    public ActionContext Context(ActionInputs? inputs = null, string name = "Test") => new()
    {
        Runner = Processes,
        Scripts = Scripts,
        Logger = Logger,
        Paths = Paths,
        Settings = Settings,
        ActionName = name,
        MachineName = "PC-TEST",
        Simulation = Simulation,
        Inputs = inputs ?? new ActionInputs(),
        Tools = Tools,
        Now = () => new DateTime(2026, 12, 4, 14, 30, 0),
    };

    public ActionRunner Runner() => new(Processes, Scripts, Logger, Paths, () => Settings, () => Simulation, "PC-TEST", Tools);

    public void Dispose()
    {
        try { Directory.Delete(Root, true); } catch { }
    }
}
