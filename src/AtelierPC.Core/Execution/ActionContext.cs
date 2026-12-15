using AtelierPC.Core.Config;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Core.Parsing;

namespace AtelierPC.Core.Execution;

/// <summary>Saisies collectées par l'interface avant l'exécution d'une action.</summary>
public sealed record ActionInputs
{
    public IReadOnlyList<SoftwareItem>? Software { get; init; }
    public OfficeRequest? Office { get; init; }
    public int? DiskNumber { get; init; }
    /// <summary>Atelier réseau (pare-feu, DNS, pause des mises à jour).</summary>
    public WorkshopRequest? Workshop { get; init; }
    /// <summary>Sauvetage de données : dossier à copier.</summary>
    public string? SourceFolder { get; init; }
    /// <summary>Sauvetage de données : dossier qui reçoit la copie.</summary>
    public string? DestinationFolder { get; init; }
    /// <summary>Programme au démarrage à activer ou désactiver.</summary>
    public Diagnostics.StartupItem? StartupItem { get; init; }
    /// <summary>Températures lues par les capteurs de l'interface (°C), pour le diagnostic et la note.</summary>
    public double? CpuTemperatureC { get; init; }
    public double? GpuTemperatureC { get; init; }
    /// <summary>Durée choisie pour un test de charge (minutes).</summary>
    public int? DurationMinutes { get; init; }
    /// <summary>Lecteur visé par le test du disque (ex. « D: ») ; null = dossier temporaire du disque système.</summary>
    public string? BenchDrive { get; init; }
}

/// <summary>
/// Demande Office. La clé n'est conservée que le temps de l'action ;
/// elle est enregistrée auprès du <see cref="Redactor"/> pour être masquée partout.
/// </summary>
public sealed class OfficeRequest
{
    public required int ProductIndex { get; init; }
    public required bool ActivateOnly { get; init; }
    /// <summary>Clé de licence, uniquement pour les éditions qui en demandent une (null sinon).</summary>
    public string? Key { get; init; }

    /// <summary>Normalise et vérifie le format : 25 caractères alphanumériques.</summary>
    public static string? NormalizeKey(string? raw)
    {
        if (raw is null) return null;
        var compact = new string(raw.Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray()).ToUpperInvariant();
        if (compact.Length != 25 || !compact.All(char.IsAsciiLetterOrDigit)) return null;
        return string.Join('-', Enumerable.Range(0, 5).Select(i => compact.Substring(i * 5, 5)));
    }
}

/// <summary>Accès aux scripts PowerShell embarqués.</summary>
public interface IScriptHost
{
    /// <summary>Chemin complet d'un script extrait (ex. « WindowsUpdate.ps1 »).</summary>
    string GetScriptPath(string scriptName);
    string PowerShellPath { get; }
    /// <summary>Dossier temporaire où les scripts sont extraits.</summary>
    string Directory { get; }
}

public sealed record ScriptRunResult(ProcessOutcome Outcome, ScriptMessage.Result? Result, IReadOnlyList<string> Json, IReadOnlyList<string> Warnings, IReadOnlyList<string> Errors)
{
    /// <summary>Convertit le résultat du script en résultat d'action.</summary>
    public ActionResult ToActionResult(string what)
    {
        if (Outcome.Simulated) return ActionResult.Ok($"{what} : simulé.");
        if (Outcome.TimedOut) return ActionResult.Failed($"{what} : délai dépassé.");
        if (Result is { } r)
        {
            return r.Status switch
            {
                "OK" => ActionResult.Ok(r.Text, r.Reboot),
                "WARN" => ActionResult.Warning(r.Text, r.Reboot),
                _ => ActionResult.Failed(r.Text),
            };
        }
        if (Errors.Count > 0) return ActionResult.Failed($"{what} : {Errors[^1]}");
        return Outcome.ExitCode == 0
            ? ActionResult.Ok($"{what} : terminé.")
            : ActionResult.Failed($"{what} : le script s'est terminé avec le code {Outcome.ExitCode}.");
    }
}

/// <summary>
/// Tout ce dont une action a besoin pour s'exécuter : lancement de commandes,
/// scripts, journal, progression, annulation, configuration et saisies.
/// </summary>
public sealed class ActionContext
{
    public required IProcessRunner Runner { get; init; }
    public required IScriptHost Scripts { get; init; }
    public required AppLogger Logger { get; init; }
    public required KitPaths Paths { get; init; }
    public required AppSettings Settings { get; init; }
    public required string ActionName { get; init; }
    public required string MachineName { get; init; }
    public IProgress<ProgressInfo>? Progress { get; init; }
    public CancellationToken Token { get; init; }

    /// <summary>
    /// Arrêt « après l'étape en cours » : vérifié avant chaque nouvelle commande ou script,
    /// sans interrompre celui qui tourne (contrairement à <see cref="Token"/>, qui le ferme).
    /// </summary>
    public CancellationToken StopToken { get; init; }
    public bool Simulation { get; init; }
    public ActionInputs Inputs { get; init; } = new();
    public ISystemTools Tools { get; init; } = new SystemTools();
    public Func<DateTime> Now { get; init; } = () => DateTime.Now;

    private string _currentStep = string.Empty;
    private int _simulated;

    /// <summary>Nombre de commandes non lancées à cause du mode simulation.</summary>
    public int SimulatedCount => Volatile.Read(ref _simulated);

    /// <summary>Signale qu'une modification a été simulée (et non faite).</summary>
    public void MarkSimulated() => Interlocked.Increment(ref _simulated);

    // --- Journal -------------------------------------------------------------

    public void Info(string message) => Logger.Write(LogLevel.Info, ActionName, message);
    public void Ok(string message) => Logger.Write(LogLevel.Ok, ActionName, message);
    public void Warn(string message) => Logger.Write(LogLevel.Warn, ActionName, message);
    public void Error(string message) => Logger.Write(LogLevel.Error, ActionName, message);

    /// <summary>Annonce une étape (journal + bandeau de progression).</summary>
    public void Step(string text, double? percent = null)
    {
        _currentStep = text;
        Logger.Write(LogLevel.Info, ActionName, text);
        Progress?.Report(new ProgressInfo(text, percent));
    }

    public void ReportPercent(double percent) => Progress?.Report(new ProgressInfo(_currentStep, percent));

    // --- Commandes -----------------------------------------------------------

    /// <summary>
    /// Lance une commande en journalisant la ligne de commande et sa sortie.
    /// En mode simulation, une commande qui modifie le système n'est pas lancée.
    /// </summary>
    public async Task<ProcessOutcome> Exec(ProcessSpec spec, bool trackPercent = false)
    {
        Token.ThrowIfCancellationRequested();
        StopToken.ThrowIfCancellationRequested();
        if (Simulation && !spec.ReadOnly)
        {
            MarkSimulated();
            Logger.Write(LogLevel.Command, ActionName, $"[SIMULATION] {spec.DisplayCommand}");
            return new ProcessOutcome(0, Array.Empty<string>(), Simulated: true);
        }

        Logger.Write(LogLevel.Command, ActionName, spec.DisplayCommand);
        var outcome = await Runner.RunAsync(spec, line =>
        {
            // Les lignes de progression alimentent la barre mais pas le journal.
            if (trackPercent && PercentParser.TryParse(line) is { } p)
            {
                ReportPercent(p);
                return;
            }
            if (PercentParser.IsBareProgress(line)) return;
            if (!spec.QuietOutput) Logger.Write(LogLevel.Output, ActionName, line);
        }, Token).ConfigureAwait(false);

        if (outcome.TimedOut) Warn($"{Path.GetFileName(spec.FileName)} : délai dépassé, commande arrêtée.");
        return outcome;
    }

    public Task<ProcessOutcome> Exec(string file, params string[] args) => Exec(new ProcessSpec(file, args));

    /// <summary>
    /// Ouvre un dossier, une page de Paramètres (ms-settings:…) ou du Store via l'Explorateur
    /// de la session, sans attendre. Exécuté aussi en simulation (n'a pas d'effet sur le système).
    /// </summary>
    public Task<ProcessOutcome> OpenInShell(string target) =>
        Exec(new ProcessSpec(Path.Combine(Tools.WindowsDir, "explorer.exe"), new[] { target }) { ReadOnly = true, Detached = true });

    public string Technician => Logger.Technician;

    public Task<ProcessOutcome> Read(string file, params string[] args) => Exec(new ProcessSpec(file, args) { ReadOnly = true, QuietOutput = true });

    /// <summary>Exécute un script PowerShell embarqué et interprète son protocole « @@ ».</summary>
    public async Task<ScriptRunResult> RunScript(string scriptName, IReadOnlyList<string>? args = null, bool readOnly = false, string? secretStdin = null, TimeSpan? timeout = null, bool quiet = false)
    {
        var argList = new List<string> { "-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Scripts.GetScriptPath(scriptName) };
        if (args is not null) argList.AddRange(args);
        var spec = new ProcessSpec(Scripts.PowerShellPath, argList)
        {
            Encoding = OutputEncoding.Utf8,
            ReadOnly = readOnly,
            SecretStdin = secretStdin,
            Timeout = timeout,
            QuietOutput = true,
        };

        Token.ThrowIfCancellationRequested();
        StopToken.ThrowIfCancellationRequested();
        if (Simulation && !readOnly)
        {
            MarkSimulated();
            Logger.Write(LogLevel.Command, ActionName, $"[SIMULATION] script {scriptName}");
            return new ScriptRunResult(new ProcessOutcome(0, Array.Empty<string>(), Simulated: true), null, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>());
        }

        Logger.Write(LogLevel.Command, ActionName, $"script {scriptName}{(args is { Count: > 0 } ? " " + string.Join(' ', args) : string.Empty)}");
        ScriptMessage.Result? result = null;
        var json = new List<string>();
        var warnings = new List<string>();
        var errors = new List<string>();

        var outcome = await Runner.RunAsync(spec, line =>
        {
            switch (ScriptMessage.Parse(line))
            {
                case ScriptMessage.Step s: Step(s.Text); break;
                case ScriptMessage.Progress p:
                    if (p.Text is not null) { _currentStep = p.Text; }
                    ReportPercent(p.Percent);
                    break;
                case ScriptMessage.Warning w: warnings.Add(w.Text); Warn(w.Text); break;
                case ScriptMessage.Error e: errors.Add(e.Text); Error(e.Text); break;
                case ScriptMessage.Result r: result = r; break;
                case ScriptMessage.Json j: json.Add(j.Payload); break;
                case ScriptMessage.Plain t: if (!quiet) Logger.Write(LogLevel.Output, ActionName, t.Text); break;
            }
        }, Token).ConfigureAwait(false);

        return new ScriptRunResult(outcome, result, json, warnings, errors);
    }
}
