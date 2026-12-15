using System.Windows.Input;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;

namespace AtelierPC.ViewModels;

/// <summary>Carte d'une action, générée à partir de sa fiche.</summary>
public sealed class ActionCardViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private string? _state;
    private string? _lastResult;
    private string _lastResultKind = "none";
    private bool _isRunning;

    public ActionDefinition Definition { get; }

    public ActionCardViewModel(MainViewModel main, ActionDefinition definition)
    {
        _main = main;
        Definition = definition;
        RunCommand = new AsyncCommand(p => _main.RunActionAsync(this, undo: false, p), _ => !_main.IsBusy);
        UndoCommand = new AsyncCommand(p => _main.RunActionAsync(this, undo: true, p), _ => !_main.IsBusy && HasUndo);
        ReportCommand = new RelayCommand(() =>
        {
            _main.Reports.Filter = Title;
            _main.CurrentPageKey = "rapports";
        });
    }

    /// <summary>Ouvre la page Rapports filtrée sur cette opération.</summary>
    public ICommand ReportCommand { get; }

    public string Title => Definition.Title;
    public string Description => Definition.Description;
    public string? Note => Definition.Note;
    public bool HasNote => !string.IsNullOrWhiteSpace(Definition.Note);
    public string RunLabel => Definition.RunLabel;
    public string UndoLabel => Definition.UndoLabel;
    public bool HasUndo => Definition.Undo is not null;
    public string? Duration => Definition.EstimatedDuration is null ? null : $"Durée : {Definition.EstimatedDuration}";
    public bool HasDuration => Definition.EstimatedDuration is not null;

    /// <summary>« safe », « mod » ou « sens » : sélectionne les couleurs du badge.</summary>
    public string RiskKind => Definition.Risk switch
    {
        RiskLevel.SansRisque => "safe",
        RiskLevel.Sensible => "sens",
        _ => "mod",
    };

    public string RiskText => Definition.Risk switch
    {
        RiskLevel.SansRisque => "Sans risque",
        RiskLevel.Sensible => "Sensible",
        _ => "Modifie le système",
    };

    public string? State
    {
        get => _state;
        private set { if (Set(ref _state, value)) OnPropertyChanged(nameof(HasState)); }
    }

    public bool HasState => !string.IsNullOrWhiteSpace(_state);

    public string? LastResult
    {
        get => _lastResult;
        private set { if (Set(ref _lastResult, value)) OnPropertyChanged(nameof(HasLastResult)); }
    }

    public bool HasLastResult => !string.IsNullOrWhiteSpace(_lastResult);

    /// <summary>« ok », « warn », « error » ou « none ».</summary>
    public string LastResultKind
    {
        get => _lastResultKind;
        private set => Set(ref _lastResultKind, value);
    }

    public bool IsRunning
    {
        get => _isRunning;
        set { if (Set(ref _isRunning, value)) OnPropertyChanged(nameof(ShowCancel)); }
    }

    /// <summary>Modèle principal (bouton d'arrêt de la tâche en cours).</summary>
    public MainViewModel Main => _main;

    /// <summary>Bouton « Annuler / Forcer l'arrêt » affiché sur la carte en cours, si l'action peut être arrêtée.</summary>
    public bool ShowCancel => _isRunning && !Definition.Uninterruptible;

    public ICommand RunCommand { get; }
    public ICommand UndoCommand { get; }

    public void SetResult(ActionResult r)
    {
        LastResultKind = r.Status switch
        {
            ActionStatus.Reussi => "ok",
            ActionStatus.ReussiAvecAvertissements => "warn",
            ActionStatus.Echec => "error",
            _ => "none",
        };
        LastResult = $"{DateTime.Now:HH:mm} · {LogEntry.StatusLabel(r.Status)} : {r.Message}";
    }

    /// <summary>Relit l'état affiché sur la carte (lecture seule, jamais journalisée).</summary>
    public async Task RefreshStateAsync()
    {
        if (Definition.ReadState is null) return;
        try
        {
            var ctx = _main.Services.Runner.CreateReadContext(Definition.Title);
            var s = await Task.Run(() => Definition.ReadState(ctx));
            State = s is null ? null : $"État actuel : {s}";
        }
        catch (Exception)
        {
            State = "État actuel : inconnu";
        }
    }
}
