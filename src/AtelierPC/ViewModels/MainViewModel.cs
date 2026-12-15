using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Security.Principal;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using AtelierPC.Core.Actions;
using AtelierPC.Core.Config;
using AtelierPC.Core.Diagnostics;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Info;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Dialogs;
using AtelierPC.Services;

namespace AtelierPC.ViewModels;

/// <summary>Ligne du journal en direct.</summary>
/// <summary>Ligne du journal en direct ; <paramref name="Action"/> = opération concernée (filtre des rapports).</summary>
public sealed record LiveLogLine(string Time, string Text, string Kind, string Action = "");

/// <summary>Modèle de la fenêtre principale : navigation, exécution des actions, bandeaux.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    public const int MaxLiveLines = 2000;

    private readonly Dictionary<string, ActionCardViewModel> _cards = new();
    private readonly DispatcherTimer _elapsedTimer;
    private readonly Stopwatch _stopwatch = new();
    private CancellationTokenSource? _cts;
    private Views.ToolboxView? _toolsView;

    public AppServices Services { get; }
    public ObservableCollection<LiveLogLine> LiveLog { get; } = new();

    public HomeViewModel Home { get; }
    public PreparationViewModel Preparation { get; }
    public MaintenanceViewModel Maintenance { get; }
    public DiagnosticViewModel Diagnostic { get; }
    public ScoreViewModel Score { get; }
    public SensorsViewModel Sensors { get; }
    public TestsViewModel Tests { get; }
    public RecoveryViewModel Recovery { get; }
    public ActionsPageViewModel Personalization { get; }
    public LogsViewModel Logs { get; }
    public ReportsViewModel Reports { get; }
    public SettingsViewModel Settings { get; }

    public MainViewModel(AppServices services)
    {
        Services = services;
        IsAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

        _elapsedTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _elapsedTimer.Tick += (_, _) => TaskElapsed = FormatElapsed(_stopwatch.Elapsed);

        // L'affichage du journal ne doit jamais faire échouer l'application (le fichier, lui, est déjà écrit).
        Services.Logger.EntryWritten += e => Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            try { AddLiveLine(e); }
            catch (Exception ex) { Debug.WriteLine($"Journal en direct : {ex.Message}"); }
        });

        Home = new HomeViewModel(this);
        Preparation = new PreparationViewModel(this);
        Maintenance = new MaintenanceViewModel(this);
        Diagnostic = new DiagnosticViewModel(this);
        Score = new ScoreViewModel(this);
        Sensors = new SensorsViewModel(this);
        Tests = new TestsViewModel(this);
        Recovery = new RecoveryViewModel(this);
        Personalization = new ActionsPageViewModel(this, AppPage.Personnalisation, "Personnalisation",
            "Réglages de confort de Windows 10 et 11, applications et confidentialité. L'état actuel est affiché sur chaque carte et tout est réversible.");
        Reports = new ReportsViewModel(this);
        Logs = new LogsViewModel(this);
        Settings = new SettingsViewModel(this);

        _currentPage = Home;

        CancelCommand = new RelayCommand(Cancel, () => IsBusy && CanCancel);
        CloseResultCommand = new RelayCommand(() => ResultVisible = false);
        OpenResultPathCommand = new RelayCommand(() => OpenInExplorer(ResultPath), () => !string.IsNullOrEmpty(ResultPath));
        ToggleLogPanelCommand = new RelayCommand(() => ShowLogPanel = !ShowLogPanel);
        ClearLiveLogCommand = new RelayCommand(() => LiveLog.Clear());
        OpenLogFolderCommand = new RelayCommand(() => OpenInExplorer(Services.Paths.LogsDir));
        GoToRecoveryCommand = new RelayCommand(() => CurrentPageKey = "recuperation");
        RestoreLabCommand = new AsyncCommand(() => RunActionAsync(Card(ActionIds.LabModeOff), false, null), () => !IsBusy);
        ChangeTechnicianCommand = new RelayCommand(ChangeTechnician, () => !IsBusy);
    }

    // --- Navigation ------------------------------------------------------------

    private string _currentPageKey = "accueil";
    private object _currentPage;

    public string CurrentPageKey
    {
        get => _currentPageKey;
        set
        {
            if (!Set(ref _currentPageKey, value)) return;
            if (value != "capteurs") Sensors.Stop();
            if (value != "recuperation") Recovery.WatchSmart = false;
            if (value == "rapports") _ = Reports.RefreshAsync();
            CurrentPage = value switch
            {
                "preparation" => Preparation,
                "maintenance" => Maintenance,
                "diagnostic" => Diagnostic,
                "note" => Score,
                "capteurs" => Sensors,
                "tests" => Tests,
                "recuperation" => Recovery,
                "personnalisation" => Personalization,
                "journaux" => Logs,
                "rapports" => Reports,
                "outils" => _toolsView ??= new Views.ToolboxView(this),
                "parametres" => Settings,
                _ => Home,
            };
            _ = OnPageShownAsync();
        }
    }

    public object CurrentPage
    {
        get => _currentPage;
        private set => Set(ref _currentPage, value);
    }

    private async Task OnPageShownAsync()
    {
        try
        {
            switch (CurrentPage)
            {
                case ActionsPageViewModel p: await p.RefreshStatesAsync(); break;
                case PreparationViewModel p: await p.RefreshStatesAsync(); break;
                case MaintenanceViewModel m: await m.RefreshAsync(); break;
                case DiagnosticViewModel d: await d.RefreshAsync(); break;
                case ScoreViewModel sc: sc.Refresh(); break;
                case SensorsViewModel se: await se.StartAsync(); break;
                case TestsViewModel t: t.Refresh(); break;
                case RecoveryViewModel r: await r.RefreshAsync(); break;
                case LogsViewModel l: l.Refresh(); break;
                case HomeViewModel h: h.RefreshRecent(); break;
            }
        }
        catch (Exception ex)
        {
            Services.Logger.Write(LogLevel.Warn, "AtelierPC", $"Actualisation de la page impossible : {ex.Message}");
        }
    }

    // --- Cartes ----------------------------------------------------------------

    public ActionCardViewModel Card(string id)
    {
        if (!_cards.TryGetValue(id, out var card))
        {
            card = new ActionCardViewModel(this, Services.Action(id));
            _cards[id] = card;
        }
        return card;
    }

    public IEnumerable<ActionCardViewModel> CardsFor(AppPage page, params string[] except) =>
        Services.Actions.Where(a => a.Page == page && !a.HiddenFromCards && !except.Contains(a.Id)).Select(a => Card(a.Id));

    // --- En-tête et état général ------------------------------------------------------

    public bool IsAdmin { get; }
    public string AppVersion => $"AtelierPC {Services.Version}";
    public string Company => Services.Settings.Brand.Company;
    public string MachineName => Services.MachineName;
    public string LogFileDisplay => Services.LogFile;
    public bool IsSimulation => Services.Preferences.Simulation;
    public string Technician => Services.Logger.Technician;

    private SystemSnapshot? _system;
    public SystemSnapshot? System
    {
        get => _system;
        set { if (Set(ref _system, value)) OnPropertyChanged(nameof(RunsAsDifferentUser)); }
    }

    public bool RunsAsDifferentUser => System?.RunsAsDifferentUser == true;

    public void NotifySimulationChanged()
    {
        OnPropertyChanged(nameof(IsSimulation));
        Home.RebuildWarnings();
    }

    private void ChangeTechnician()
    {
        var prefs = Services.Preferences;
        var dlg = DialogService.Show(new TechnicianDialog(prefs.Technicians, Technician, allowCancel: true));
        if (dlg.ShowDialog() != true || dlg.SelectedName is null) return;
        SetTechnician(dlg.SelectedName);
    }

    public void SetTechnician(string name)
    {
        var prefs = Services.Preferences;
        if (!prefs.Technicians.Contains(name, StringComparer.OrdinalIgnoreCase)) prefs.Technicians.Add(name);
        prefs.LastTechnician = name;
        Services.SavePreferences();
        Services.Logger.Technician = name;
        Services.Logger.Write(LogLevel.Info, "AtelierPC", $"Technicien : {name}");
        OnPropertyChanged(nameof(Technician));
        Settings.RefreshTechnicians();
    }

    // --- Mode labo -----------------------------------------------------------------------

    private bool _labActive;
    private string? _labSince;

    public bool LabActive
    {
        get => _labActive;
        private set => Set(ref _labActive, value);
    }

    public string? LabSince
    {
        get => _labSince;
        private set => Set(ref _labSince, value);
    }

    public void RefreshLabState()
    {
        var snap = Services.States.LoadLab(Services.MachineName);
        LabActive = snap is not null;
        LabSince = snap is null ? null : $"Mode labo actif depuis le {snap.CreatedAt:dd/MM à HH:mm} ({snap.Technician})";
    }

    // --- Tâche en cours ----------------------------------------------------------------------

    private bool _isBusy;
    private string _taskTitle = string.Empty;
    private string _taskStep = string.Empty;
    private double _taskPercent;
    private bool _taskIndeterminate = true;
    private string _taskElapsed = "00:00";
    private bool _canCancel;

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!Set(ref _isBusy, value)) return;
            OnPropertyChanged(nameof(CannotCancel));
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public string TaskTitle { get => _taskTitle; private set => Set(ref _taskTitle, value); }
    public string TaskStep { get => _taskStep; private set => Set(ref _taskStep, value); }
    public double TaskPercent { get => _taskPercent; private set => Set(ref _taskPercent, value); }
    public bool TaskIndeterminate { get => _taskIndeterminate; private set => Set(ref _taskIndeterminate, value); }
    public string TaskElapsed { get => _taskElapsed; private set => Set(ref _taskElapsed, value); }
    public bool CanCancel { get => _canCancel; private set { if (Set(ref _canCancel, value)) OnPropertyChanged(nameof(CannotCancel)); } }

    // --- Arrêt d'une tâche en cours ----------------------------------------------------------------

    /// <summary>Comment la tâche en cours peut être arrêtée.</summary>
    private enum CancelMode
    {
        /// <summary>Aucun arrêt possible sans risque (mode labo, état des disques).</summary>
        Aucun,
        /// <summary>Arrêt immédiat sans danger (mesures, lectures, tests).</summary>
        Immediat,
        /// <summary>Arrêt après la commande en cours ; ensuite, arrêt forcé possible.</summary>
        ApresEtape,
        /// <summary>Arrêt « après l'étape » déjà demandé : le bouton propose l'arrêt forcé.</summary>
        Force,
    }

    private CancelMode _cancelMode;
    private CancellationTokenSource? _stopCts;
    private string _cancelLabel = "Arrêter";

    /// <summary>Texte du bouton d'arrêt (bandeau de tâche et carte en cours).</summary>
    public string CancelLabel { get => _cancelLabel; private set => Set(ref _cancelLabel, value); }

    /// <summary>Vrai pendant une tâche qui ne peut pas être interrompue : un message l'explique.</summary>
    public bool CannotCancel => IsBusy && !_canCancel && _cancelMode == CancelMode.Aucun;

    private void SetCancel(CancelMode mode)
    {
        _cancelMode = mode;
        CancelLabel = mode switch
        {
            CancelMode.ApresEtape => "Annuler",
            CancelMode.Force => "Forcer l'arrêt",
            _ => "Arrêter",
        };
        CanCancel = mode != CancelMode.Aucun;
        OnPropertyChanged(nameof(CannotCancel));
    }

    private void Cancel()
    {
        switch (_cancelMode)
        {
            case CancelMode.Immediat:
                _cts?.Cancel();
                CanCancel = false;
                TaskStep = "Arrêt demandé…";
                break;
            case CancelMode.ApresEtape:
                _stopCts?.Cancel();
                SetCancel(CancelMode.Force);
                TaskStep = "Annulation demandée : la commande en cours se termine, puis l'opération s'arrête. « Forcer l'arrêt » si elle reste bloquée.";
                Services.Logger.Write(LogLevel.Warn, TaskTitle, "Annulation demandée par le technicien (après la commande en cours).");
                break;
            case CancelMode.Force:
                if (!DialogService.Confirm("Forcer l'arrêt",
                        $"Fermer immédiatement la commande en cours de « {TaskTitle} » ?\n\nUne installation, une mise à jour ou une réparation interrompue peut laisser le logiciel ou Windows dans un état incomplet. À utiliser seulement si l'opération est bloquée.",
                        "Forcer l'arrêt", DialogKind.Danger))
                    return;
                _cts?.Cancel();
                CanCancel = false;
                TaskStep = "Arrêt forcé…";
                Services.Logger.Write(LogLevel.Warn, TaskTitle, "Arrêt forcé demandé par le technicien.");
                break;
        }
    }

    // --- Bandeau de résultat ---------------------------------------------------------------------

    private bool _resultVisible;
    private string _resultKind = "ok";
    private string _resultTitle = string.Empty;
    private string _resultMessage = string.Empty;
    private string? _resultPath;

    public bool ResultVisible { get => _resultVisible; private set => Set(ref _resultVisible, value); }
    public string ResultKind { get => _resultKind; private set => Set(ref _resultKind, value); }
    public string ResultTitle { get => _resultTitle; private set => Set(ref _resultTitle, value); }
    public string ResultMessage { get => _resultMessage; private set => Set(ref _resultMessage, value); }
    public string? ResultPath
    {
        get => _resultPath;
        private set { if (Set(ref _resultPath, value)) OnPropertyChanged(nameof(HasResultPath)); }
    }
    public bool HasResultPath => !string.IsNullOrEmpty(_resultPath);

    // --- Journal en direct ------------------------------------------------------------------------

    private bool _showLogPanel;
    public bool ShowLogPanel { get => _showLogPanel; set => Set(ref _showLogPanel, value); }

    private void AddLiveLine(LogEntry e)
    {
        string kind = e.Level switch
        {
            LogLevel.Ok => "ok",
            LogLevel.Warn => "warn",
            LogLevel.Error => "error",
            LogLevel.Command => "cmd",
            LogLevel.Output => "muted",
            LogLevel.Start => "start",
            LogLevel.End => LogEntry.ParseEndStatus(e.Message) switch
            {
                ActionStatus.Reussi => "ok",
                ActionStatus.ReussiAvecAvertissements => "warn",
                ActionStatus.Echec => "error",
                _ => "muted",
            },
            _ => "text",
        };
        string text = e.Level switch
        {
            LogLevel.Command => "> " + e.Message,
            LogLevel.Start => $"▶ {e.Action} ({e.Technician})",
            LogLevel.End => $"■ {e.Action} : {e.Message}",
            _ => e.Message,
        };
        var line = new LiveLogLine(e.Time.ToString("HH:mm:ss"), text, kind, e.Action);
        LiveLog.Add(line);
        Reports.Add(e, line);
        while (LiveLog.Count > MaxLiveLines) LiveLog.RemoveAt(0);
    }

    // --- Commandes --------------------------------------------------------------------------------

    public ICommand CancelCommand { get; }
    public ICommand CloseResultCommand { get; }
    public ICommand OpenResultPathCommand { get; }
    public ICommand ToggleLogPanelCommand { get; }
    public ICommand ClearLiveLogCommand { get; }
    public ICommand OpenLogFolderCommand { get; }
    public ICommand GoToRecoveryCommand { get; }
    public ICommand RestoreLabCommand { get; }
    public ICommand ChangeTechnicianCommand { get; }

    // --- Exécution d'une action -----------------------------------------------------------------------

    /// <summary>
    /// Parcours complet : saisies, confirmation, vérification réseau, exécution en arrière-plan
    /// avec progression, affichage du résultat, puis rafraîchissement des écrans.
    /// </summary>
    /// <summary>
    /// Lance une action : saisie, confirmation, exécution, affichage du résultat.
    /// Renvoie le résultat, ou null si l'action n'a pas été lancée (occupé, refus, saisie annulée).
    /// <paramref name="confirmed"/> : la confirmation a déjà été demandée par l'appelant (file d'installation).
    /// </summary>
    public async Task<ActionResult?> RunActionAsync(ActionCardViewModel card, bool undo, object? parameter, bool confirmed = false)
    {
        if (IsBusy || Services.Runner.IsBusy) return null;
        var def = card.Definition;

        // 1. Saisies
        ActionInputs inputs;
        if (undo)
        {
            inputs = new ActionInputs();
        }
        else
        {
            switch (def.Input)
            {
                case ActionInputKind.Office:
                    var setup = Services.Paths.Resolve(Services.Settings.Office.SetupPath);
                    var dlg = DialogService.Show(new OfficeDialog(Services.Settings.Office, setup));
                    if (dlg.ShowDialog() != true || dlg.Request is null) return null;
                    inputs = new ActionInputs { Office = dlg.Request };
                    break;
                case ActionInputKind.Disk:
                    if (parameter is not int disk) return null;
                    inputs = new ActionInputs { DiskNumber = disk };
                    break;
                case ActionInputKind.FolderPair:
                    var pair = parameter as ActionInputs;
                    var invalid = DiskActions.ValidateRescue(pair?.SourceFolder, pair?.DestinationFolder);
                    if (pair is null || invalid is not null)
                    {
                        DialogService.Inform("Sauvetage de données", invalid ?? "Choisissez le dossier à sauver et la destination.", DialogKind.Warning);
                        return null;
                    }
                    inputs = pair;
                    break;
                case ActionInputKind.SoftwareSelection:
                    var list = parameter as IReadOnlyList<SoftwareItem>;
                    if (list is { Count: 0 })
                    {
                        DialogService.Inform("Aucun logiciel coché", "Cochez au moins un logiciel à installer.");
                        return null;
                    }
                    inputs = new ActionInputs { Software = list };
                    break;
                default:
                    inputs = parameter as ActionInputs ?? new ActionInputs();
                    break;
            }
        }

        // Températures du moment, pour le diagnostic complet et la note.
        if (!undo && def.Id == PcDiagnosticActions.FullDiagnosticId)
        {
            try
            {
                if (await Services.Sensors.EnsureOpenAsync())
                {
                    await Task.Run(() => Services.Sensors.Read());
                    inputs = inputs with { CpuTemperatureC = Services.Sensors.CpuTemperature, GpuTemperatureC = Services.Sensors.GpuTemperature };
                }
            }
            catch (Exception ex)
            {
                Services.Logger.Write(LogLevel.Warn, "Capteurs", $"Températures non lues : {ex.Message}");
            }
        }

        // 2. Confirmation (la saisie Office vaut confirmation)
        string? confirm = undo ? def.UndoConfirmation : def.Input == ActionInputKind.Office ? null : def.Confirmation;
        if (!undo && confirm is null && def.Risk == RiskLevel.Sensible) confirm = "Cette action est sensible. Continuer ?";
        if (confirm is not null && !confirmed)
        {
            var kind = def.Risk == RiskLevel.Sensible ? DialogKind.Danger : DialogKind.Warning;
            var label = undo ? def.UndoLabel : def.RunLabel;
            if (inputs?.Workshop is { } workshop) confirm += "\n\n" + workshop.Summary;
            if (IsSimulation) confirm += "\n\nMode simulation actif : aucune modification ne sera réellement faite.";
            if (!DialogService.Confirm(undo ? $"{def.Title} : {def.UndoLabel}" : def.Title, confirm, label, kind)) return null;
        }

        // 3. Réseau
        if (!undo && def.NeedsInternet && !NetworkInterface.GetIsNetworkAvailable())
        {
            if (!DialogService.Confirm("Pas de réseau détecté",
                    "Cette action a besoin d'Internet et aucune connexion réseau n'est active. Lancer quand même ?", "Lancer quand même")) return null;
        }

        // 4. Exécution
        ResultVisible = false;
        IsBusy = true;
        card.IsRunning = true;
        ShowLogPanel = true;
        TaskTitle = undo ? $"{def.Title} : {def.UndoLabel}" : def.Title;
        TaskStep = "Démarrage…";
        TaskPercent = 0;
        TaskIndeterminate = true;
        SetCancel(def.Uninterruptible ? CancelMode.Aucun : def.Cancellable && !undo ? CancelMode.Immediat : CancelMode.ApresEtape);
        TaskElapsed = "00:00";
        _stopwatch.Restart();
        _elapsedTimer.Start();
        _cts = new CancellationTokenSource();
        _stopCts = new CancellationTokenSource();

        var progress = new Progress<ProgressInfo>(p =>
        {
            if (!string.IsNullOrWhiteSpace(p.Step)) TaskStep = p.Step;
            if (p.Percent is { } v) { TaskPercent = v; TaskIndeterminate = false; }
        });

        ActionResult result;
        try
        {
            result = await Services.Runner.RunAsync(def, undo, inputs, progress, _cts.Token, _stopCts.Token);
        }
        finally
        {
            _elapsedTimer.Stop();
            _stopwatch.Stop();
            _cts.Dispose();
            _cts = null;
            _stopCts.Dispose();
            _stopCts = null;
            card.IsRunning = false;
            IsBusy = false;
            SetCancel(CancelMode.Aucun);
        }

        // 5. Résultat
        card.SetResult(result);
        ShowResult(TaskTitle, result);

        switch (result.Data)
        {
            case IReadOnlyList<RecoveryKeyInfo> keys when keys.Count > 0:
                var title = def.Id == PcDiagnosticActions.OemKeyId ? "Clé Windows du BIOS" : null;
                DialogService.Show(new SecretsDialog(keys, title)).ShowDialog();
                break;
            case DiagnosticOutcome outcome:
                Diagnostic.SetOutcome(outcome, result.OutputPath);
                Score.Refresh();
                Home.RefreshScore();
                break;
            case UpgradeCheck check:
                DialogService.Show(new ChecksDialog("Compatibilité et version de Windows", $"{result.Message}\n\n{check.Path}", check.Checks)).ShowDialog();
                break;
            case IReadOnlyList<DiskHealthEntry> disks:
                Recovery.SetSmart(disks);
                break;
        }

        if (result.RebootRequired && !IsSimulation && result.Status != ActionStatus.Annule)
            AskRestart();

        await RefreshAfterActionAsync();
        return result;
    }

    private void ShowResult(string title, ActionResult r)
    {
        ResultKind = r.Status switch
        {
            ActionStatus.Reussi => "ok",
            ActionStatus.ReussiAvecAvertissements => "warn",
            ActionStatus.Echec => "error",
            _ => "muted",
        };
        ResultTitle = $"{title} : {LogEntry.StatusLabel(r.Status)}";
        ResultMessage = r.Message + (r.RebootRequired ? " Un redémarrage est nécessaire." : string.Empty);
        ResultPath = r.OutputPath;
        ResultVisible = true;
        CommandManager.InvalidateRequerySuggested();
    }

    private void AskRestart()
    {
        if (!DialogService.Confirm("Redémarrage nécessaire",
                "Un redémarrage est nécessaire pour terminer. Redémarrer le poste dans 30 secondes ?\n\nAnnulation possible avec la commande « shutdown /a ».",
                "Redémarrer", DialogKind.Warning)) return;
        try
        {
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (var a in new[] { "/r", "/t", "30", "/c", "AtelierPC : redémarrage demandé par le technicien." }) psi.ArgumentList.Add(a);
            Process.Start(psi)?.Dispose();
            Services.Logger.Write(LogLevel.Warn, "AtelierPC", "Redémarrage du poste programmé dans 30 secondes.");
        }
        catch (Exception ex)
        {
            DialogService.Inform("Redémarrage impossible", ex.Message, DialogKind.Error);
        }
    }

    private async Task RefreshAfterActionAsync()
    {
        RefreshLabState();
        Home.RefreshRecent();
        switch (CurrentPage)
        {
            case ActionsPageViewModel p: await p.RefreshStatesAsync(); break;
            case RecoveryViewModel r: await r.RefreshAsync(); break;
            case PreparationViewModel p: await p.RefreshStatesAsync(); break;
            case MaintenanceViewModel m: await Task.WhenAll(m.Cards.Select(c => c.RefreshStateAsync())); break;
            case DiagnosticViewModel d: await d.RefreshAsync(); break;
            case TestsViewModel t: t.Refresh(); break;
            case ScoreViewModel sc: sc.Refresh(); break;
            case LogsViewModel l: l.Refresh(); break;
        }
    }

    // --- Démarrage et fermeture ----------------------------------------------------------------

    public async Task StartAsync()
    {
        var log = Services.Logger;
        log.Write(LogLevel.Info, "AtelierPC", $"Démarrage de {AppVersion} sur {MachineName} - technicien {Technician}.");
        log.Write(LogLevel.Info, "AtelierPC", $"Clé : {Services.Paths.Root} - données : {Services.Paths.DataRoot}");
        if (IsSimulation) log.Write(LogLevel.Warn, "AtelierPC", "MODE SIMULATION : aucune modification ne sera faite.");
        if (!IsAdmin) log.Write(LogLevel.Warn, "AtelierPC", "Droits administrateur absents : la plupart des actions échoueront.");
        foreach (var w in Services.StartupWarnings) log.Write(LogLevel.Warn, "AtelierPC", w);

        RefreshLabState();
        if (LabActive) log.Write(LogLevel.Warn, "AtelierPC", LabSince ?? "Mode labo actif.");
        await Home.LoadAsync();
    }

    /// <summary>Vrai si l'application peut se fermer (confirmations éventuelles).</summary>
    public bool ConfirmClose()
    {
        if (IsBusy && !DialogService.Confirm("Action en cours",
                $"« {TaskTitle} » est en cours. Quitter maintenant peut laisser une opération inachevée sur ce poste. Quitter quand même ?",
                "Quitter", DialogKind.Danger))
            return false;
        if (LabActive && !DialogService.Confirm("Mode labo toujours actif",
                "Le mode labo est encore actif sur ce poste (montage automatique désactivé, TRIM désactivé…). Pensez à revenir à l'état d'origine avant de rendre le poste. Quitter quand même ?",
                "Quitter", DialogKind.Warning))
            return false;
        Services.Logger.Write(LogLevel.Info, "AtelierPC", "Fermeture.");
        return true;
    }

    // --- Utilitaires ------------------------------------------------------------------------------

    public static void OpenInExplorer(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            if (File.Exists(path))
                Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { "/select,", path }, UseShellExecute = false })?.Dispose();
            else
            {
                Directory.CreateDirectory(path);
                Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { path }, UseShellExecute = false })?.Dispose();
            }
        }
        catch (Exception ex)
        {
            DialogService.Inform("Ouverture impossible", ex.Message, DialogKind.Error);
        }
    }

    private static string FormatElapsed(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";
}
