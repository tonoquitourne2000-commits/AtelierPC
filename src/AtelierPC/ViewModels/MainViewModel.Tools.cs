using System.IO;
using System.Windows.Input;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Dialogs;
using AtelierPC.Services;

namespace AtelierPC.ViewModels;

/// <summary>Tâches longues hors catalogue d'actions : test de stabilité et outils interactifs.</summary>
public sealed partial class MainViewModel
{
    private StressSnapshot? _stress;
    private string _stressResult = "Aucun test lancé.";

    /// <summary>Dernier état publié par le test de stabilité en cours (null si aucun).</summary>
    public StressSnapshot? StressLive
    {
        get => _stress;
        private set => Set(ref _stress, value);
    }

    public string StressResult
    {
        get => _stressResult;
        private set => Set(ref _stressResult, value);
    }

    private bool _isStressRunning;
    /// <summary>Vrai pendant un test de stabilité (affichage du suivi en direct).</summary>
    public bool IsStressRunning { get => _isStressRunning; private set => Set(ref _isStressRunning, value); }

    /// <summary>Résultat du dernier test de stabilité, pour les rapports.</summary>
    public StressOutcome? LastStress { get; private set; }

    /// <summary>
    /// Lance un test de stabilité après confirmation. Le bouton Arrêter de la barre de tâche l'interrompt.
    /// Le résultat est journalisé, affiché et conservé pour les rapports (Etat\&lt;PC&gt;_tests.json).
    /// </summary>
    public async Task<StressOutcome?> RunStressAsync(StressPlan plan, string title)
    {
        if (IsBusy || Services.Runner.IsBusy)
        {
            StressResult = "Une tâche est déjà en cours.";
            return null;
        }
        if (!DialogService.Confirm(title,
                $"Test de charge : {plan.Components}, {(plan.Minutes == 0 ? "jusqu'à l'arrêt manuel" : $"{plan.Minutes} min")}, seuil {plan.Limit} °C.\n\n" +
                "Le PC va chauffer et les ventilateurs accélérer. Vérifiez qu'ils tournent, branchez le chargeur, et évitez de lancer ce test sur un disque suspect. " +
                "Le test s'arrête de lui-même au seuil de température, à la première erreur matérielle signalée par Windows, et à tout moment avec « Arrêter ».",
                "Lancer le test", DialogKind.Warning))
            return null;

        TaskTitle = title;
        TaskStep = "Vérification des capteurs de température…";
        TaskPercent = 0;
        TaskIndeterminate = true;
        SetCancel(CancelMode.Immediat);
        IsBusy = true;
        IsStressRunning = true;
        StressLive = null;
        ResultVisible = false;
        StressResult = TaskStep;
        _stopwatch.Restart();
        _elapsedTimer.Start();
        _cts = new CancellationTokenSource();
        var log = Services.Logger;
        log.Write(LogLevel.Start, title, plan.Components);

        StressOutcome? outcome = null;
        try
        {
            var progress = new Progress<StressSnapshot>(s =>
            {
                StressLive = s;
                if (s.Percent is double pct)
                {
                    TaskIndeterminate = false;
                    TaskPercent = pct;
                }
                TaskStep = $"Charge {s.Ceiling} % · {s.MaxTemperature:F0} °C · {s.Errors} erreur(s) · reste {s.Remaining}";
            });
            var runner = new StressRunner(Services.Sensors, log);
            var header = $"{DateTime.Now:s} · {MachineName} · {System?.SerialNumber} · {Technician} · {title}";
            outcome = await runner.RunAsync(plan, Services.Paths.ReportFolder(MachineName, DateTime.Now), header, progress, _cts.Token);
            Save(plan, outcome);
        }
        catch (Exception ex)
        {
            outcome = new StressOutcome(ActionResult.Failed(ex.Message), StressLive ?? new StressSnapshot(), "", DateTime.Now, _stopwatch.Elapsed, null, null, null, 0);
        }
        finally
        {
            _elapsedTimer.Stop();
            _stopwatch.Stop();
            _cts?.Dispose();
            _cts = null;
            SetCancel(CancelMode.Aucun);
            IsBusy = false;
            IsStressRunning = false;
        }

        LastStress = outcome;
        var result = outcome.Result with { OutputPath = string.IsNullOrEmpty(outcome.TracePath) ? null : outcome.TracePath };
        log.Write(LogLevel.End, title, LogEntry.EndMessage(result));
        StressResult = result.Message;
        ShowResult(title, result);
        Tests.Refresh();
        CommandManager.InvalidateRequerySuggested();
        return outcome;
    }

    /// <summary>Enregistre le résultat de chaque composant testé (dernier test de chaque type).</summary>
    private void Save(StressPlan plan, StressOutcome o)
    {
        try
        {
            var entry = new StabilityResult
            {
                Date = o.Start,
                Minutes = Math.Round(o.Duration.TotalMinutes, 1),
                Status = o.Result.Status.ToString(),
                Message = o.Result.Message,
                Errors = o.Last.Errors,
                MaxTemperatureC = o.MaxTemperature is double m ? Math.Round(m, 1) : null,
                AverageTemperatureC = o.AverageTemperature is double a ? Math.Round(a, 1) : null,
                Load = plan.Load,
                Limit = plan.Limit,
                Detail = plan.Components,
            };
            new BenchStore(Services.Paths).Update(MachineName, b =>
            {
                if (plan.Cpu) b.CpuStability = entry with { Detail = $"{o.Last.CpuCycles:N0} calculs vérifiés{(o.Last.PeakClockMHz is double mhz ? $" · fréquence maximale {mhz:F0} MHz" : "")}" };
                if (plan.Ram) b.RamStability = entry with { Detail = $"{o.TestedRamMiB:N0} Mio testés · {o.Last.RamPasses} passe(s) · {o.Last.RamCheckedMiB:N0} Mio relus" };
                if (plan.Gpu is { } g) b.GpuStability = entry with { Detail = $"{g.Label} · {o.Last.GpuFrames:N0} cycles vérifiés{(o.Last.VramUsedMiB is double v ? $" · mémoire vidéo {v:N0} Mio" : "")}", MaxTemperatureC = o.Last.GpuTemperature ?? entry.MaxTemperatureC };
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Services.Logger.Write(LogLevel.Warn, "Stabilité", $"Résultat non enregistré : {ex.Message}");
        }
    }

    /// <summary>
    /// Exécute un outil interactif (Boîte à outils, Atelier réseau) avec la barre de tâche, le journal et l'annulation.
    /// <paramref name="approval"/> non nul : modification du système, confirmation demandée (et refusée en simulation).
    /// </summary>
    public async Task<string> RunTool(string title, string? approval, Func<CancellationToken, Task<string>> work, bool cancellable = true)
    {
        if (IsBusy || Services.Runner.IsBusy) return "Une tâche est déjà en cours.";
        if (approval is not null)
        {
            if (RunsAsDifferentUser) return "Le compte qui exécute AtelierPC n'est pas celui de la session ouverte : opération bloquée.";
            if (IsSimulation)
            {
                Services.Logger.Write(LogLevel.Info, title, "[SIMULATION] Aucune modification.");
                return "Mode simulation : aucune modification.";
            }
            if (!DialogService.Confirm(title, approval, "Continuer", DialogKind.Warning)) return "Opération annulée.";
        }

        _cts = new CancellationTokenSource();
        TaskTitle = title;
        TaskStep = "En cours…";
        TaskPercent = 0;
        TaskIndeterminate = true;
        SetCancel(cancellable ? CancelMode.Immediat : CancelMode.Aucun);
        IsBusy = true;
        ResultVisible = false;
        _stopwatch.Restart();
        _elapsedTimer.Start();
        Services.Logger.Write(LogLevel.Start, title, "Début");
        ActionResult result;
        try
        {
            result = ActionResult.Ok(await work(_cts.Token));
        }
        catch (OperationCanceledException)
        {
            result = ActionResult.Cancelled();
        }
        catch (Exception ex)
        {
            result = ActionResult.Failed(ex.Message);
        }
        finally
        {
            _elapsedTimer.Stop();
            _stopwatch.Stop();
            _cts?.Dispose();
            _cts = null;
            SetCancel(CancelMode.Aucun);
            IsBusy = false;
        }
        Services.Logger.Write(LogLevel.End, title, LogEntry.EndMessage(result));
        ShowResult(title, result);
        return result.Message;
    }
}
