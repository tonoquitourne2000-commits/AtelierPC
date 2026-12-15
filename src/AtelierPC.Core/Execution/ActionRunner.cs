using AtelierPC.Core.Config;
using AtelierPC.Core.Info;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;

namespace AtelierPC.Core.Execution;

/// <summary>
/// Exécute les actions une par une, avec journal de début et de fin,
/// gestion des erreurs inattendues et de l'annulation.
/// </summary>
public sealed class ActionRunner
{
    private readonly IProcessRunner _processes;
    private readonly IScriptHost _scripts;
    private readonly AppLogger _logger;
    private readonly KitPaths _paths;
    private readonly Func<AppSettings> _settings;
    private readonly Func<bool> _simulation;
    private readonly ISystemTools _tools;
    private int _busy;

    public string MachineName { get; }

    public ActionRunner(IProcessRunner processes, IScriptHost scripts, AppLogger logger, KitPaths paths,
        Func<AppSettings> settings, Func<bool> simulation, string machineName, ISystemTools? tools = null)
    {
        _processes = processes;
        _scripts = scripts;
        _logger = logger;
        _paths = paths;
        _settings = settings;
        _simulation = simulation;
        _tools = tools ?? new SystemTools();
        MachineName = machineName;
    }

    public bool IsBusy => Volatile.Read(ref _busy) == 1;

    /// <summary>Lance une action (ou son annulation). Une seule à la fois.</summary>
    public async Task<ActionResult> RunAsync(ActionDefinition action, bool undo, ActionInputs? inputs, IProgress<ProgressInfo>? progress, CancellationToken token, CancellationToken stopToken = default)
    {
        var body = undo ? action.Undo : action.Run;
        if (body is null) return ActionResult.Failed("Cette action ne peut pas être annulée.");
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return ActionResult.Failed("Une autre action est déjà en cours.");

        string name = undo ? $"{action.Title} ({action.UndoLabel})" : action.Title;
        bool simulation = _simulation();
        try
        {
            _logger.Write(LogLevel.Start, name, simulation ? "Début (MODE SIMULATION : aucune modification)" : "Début");
            var ctx = new ActionContext
            {
                Runner = _processes,
                Scripts = _scripts,
                Logger = _logger,
                Paths = _paths,
                Settings = _settings(),
                ActionName = name,
                MachineName = MachineName,
                Progress = progress,
                Token = token,
                StopToken = action.Uninterruptible ? CancellationToken.None : stopToken,
                Simulation = simulation,
                Inputs = inputs ?? new ActionInputs(),
                Tools = _tools,
            };

            ActionResult result;
            try
            {
                result = await Task.Run(() => body(ctx), CancellationToken.None).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                result = ActionResult.Cancelled();
            }
            catch (Exception ex)
            {
                result = ActionResult.Failed($"Erreur inattendue : {ex.Message}");
                _logger.Write(LogLevel.Error, name, $"{ex.GetType().Name} : {ex.Message}");
            }

            // Préfixe seulement si une modification a réellement été simulée (les lectures, elles, ont eu lieu).
            if (ctx.SimulatedCount > 0 && result.Status != ActionStatus.Annule)
                result = result with { Message = "[Simulation] " + result.Message };

            // Ligne FIN : son préfixe ([Réussi], [Échec]…) porte le statut et sert à l'historique.
            _logger.Write(LogLevel.End, name, LogEntry.EndMessage(result));
            return result;
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    /// <summary>
    /// Contexte de lecture seule pour l'interface (fiche du poste, états) :
    /// rien n'est écrit dans le journal, et le mode simulation n'empêche pas les lectures.
    /// </summary>
    /// <summary>Contexte pour les outils interactifs (Boîte à outils, Atelier réseau) : journalisé, annulable.</summary>
    public ActionContext ToolContext(string name, CancellationToken token) => new()
    {
        Runner = _processes,
        Scripts = _scripts,
        Logger = _logger,
        Paths = _paths,
        Settings = _settings(),
        ActionName = name,
        MachineName = MachineName,
        Token = token,
        Simulation = _simulation(),
        Tools = _tools,
    };

    public ActionContext CreateReadContext(string name, CancellationToken token = default) => new()
    {
        Runner = _processes,
        Scripts = _scripts,
        Logger = new AppLogger { Technician = _logger.Technician },
        Paths = _paths,
        Settings = _settings(),
        ActionName = name,
        MachineName = MachineName,
        Token = token,
        Simulation = true,
        Tools = _tools,
    };

    public async Task<SystemSnapshot?> ReadSystemAsync(CancellationToken token = default)
    {
        var ctx = CreateReadContext("Fiche du poste", token);
        var r = await ctx.RunScript("SystemInfo.ps1", readOnly: true, quiet: true, timeout: TimeSpan.FromMinutes(2)).ConfigureAwait(false);
        return r.Json.Count > 0 ? SystemSnapshot.FromJson(r.Json[^1]) : null;
    }
}
