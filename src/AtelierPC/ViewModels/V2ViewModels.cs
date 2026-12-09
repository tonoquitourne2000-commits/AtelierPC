using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows.Input;
using System.Windows.Threading;
using AtelierPC.Core.Actions;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Diagnostics;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Core.Reports;
using AtelierPC.Dialogs;
using AtelierPC.Services;

namespace AtelierPC.ViewModels;

/// <summary>Point de contrôle affiché dans une liste (diagnostic, compatibilité…).</summary>
public sealed class CheckRow
{
    public CheckRow(CheckItem c)
    {
        Category = c.Category;
        Title = c.Title;
        Detail = c.Detail;
        Advice = c.Advice;
        StatusLabel = c.StatusLabel;
        Kind = c.Status switch { CheckStatus.Ok => "ok", CheckStatus.Attention => "warn", CheckStatus.Probleme => "error", _ => "info" };
    }

    public string Category { get; }
    public string Title { get; }
    public string Detail { get; }
    public string? Advice { get; }
    public bool HasAdvice => !string.IsNullOrWhiteSpace(Advice);
    public string StatusLabel { get; }
    /// <summary>« ok », « warn », « error » ou « info ».</summary>
    public string Kind { get; }
}

public sealed record CheckGroup(string Title, IReadOnlyList<CheckRow> Items);

// ============================================================================
// Maintenance : cartes + programmes au démarrage
// ============================================================================

public sealed class StartupRow : ObservableObject
{
    public StartupRow(StartupItem item, ICommand toggle)
    {
        Item = item;
        ToggleCommand = toggle;
    }

    public StartupItem Item { get; }
    public string Name => Item.Name;
    public string Location => Item.LocationLabel;
    public string Command => Item.Command;
    public bool Enabled => Item.Enabled;
    public string StateLabel => Item.Enabled ? "Activé" : "Désactivé";
    public string ActionLabel => Item.Enabled ? "Désactiver" : "Activer";
    public ICommand ToggleCommand { get; }
}

public sealed class MaintenanceViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private bool _loadingStartup;
    private string? _startupInfo;

    public MaintenanceViewModel(MainViewModel main)
    {
        _main = main;
        Cards = new ObservableCollection<ActionCardViewModel>(main.CardsFor(AppPage.Maintenance));
        _setCard = main.Card(PcDiagnosticActions.StartupSetId);
        ToggleStartupCommand = new AsyncCommand(ToggleAsync, p => !_main.IsBusy && p is StartupRow);
        RefreshStartupCommand = new AsyncCommand(RefreshStartupAsync, () => !LoadingStartup);
    }

    private readonly ActionCardViewModel _setCard;
    public ObservableCollection<ActionCardViewModel> Cards { get; }
    public ObservableCollection<StartupRow> Startup { get; } = new();
    public ICommand ToggleStartupCommand { get; }
    public ICommand RefreshStartupCommand { get; }

    public bool LoadingStartup { get => _loadingStartup; private set => Set(ref _loadingStartup, value); }
    public string? StartupInfo { get => _startupInfo; private set => Set(ref _startupInfo, value); }

    public async Task RefreshAsync()
    {
        await Task.WhenAll(Cards.Select(c => c.RefreshStateAsync()));
        await RefreshStartupAsync();
    }

    public async Task RefreshStartupAsync()
    {
        if (LoadingStartup) return;
        LoadingStartup = true;
        try
        {
            var ctx = _main.Services.Runner.CreateReadContext("Programmes au démarrage");
            var r = await Task.Run(() => PcDiagnosticActions.RunStartupList(ctx));
            Startup.Clear();
            if (r.Data is List<StartupItem> items)
                foreach (var i in items.OrderBy(i => !i.Enabled).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase))
                    Startup.Add(new StartupRow(i, ToggleStartupCommand));
            StartupInfo = r.Status == ActionStatus.Echec ? r.Message : r.Message;
        }
        catch (Exception ex)
        {
            StartupInfo = $"Lecture impossible : {ex.Message}";
        }
        finally
        {
            LoadingStartup = false;
        }
    }

    private async Task ToggleAsync(object? p)
    {
        if (p is not StartupRow row) return;
        var wanted = new StartupItem { Location = row.Item.Location, LocationLabel = row.Item.LocationLabel, Name = row.Item.Name, Command = row.Item.Command, Enabled = !row.Item.Enabled };
        await _main.RunActionAsync(_setCard, false, new ActionInputs { StartupItem = wanted });
        await RefreshStartupAsync();
    }
}

// ============================================================================
// Diagnostic : diagnostic complet (résultats détaillés) + autres outils
// ============================================================================

public sealed class DiagnosticViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private string? _reportPath;
    private string? _summary;

    public DiagnosticViewModel(MainViewModel main)
    {
        _main = main;
        FullCard = main.Card(PcDiagnosticActions.FullDiagnosticId);
        Cards = new ObservableCollection<ActionCardViewModel>(main.CardsFor(AppPage.Diagnostic, PcDiagnosticActions.FullDiagnosticId));
        OpenReportCommand = new RelayCommand(() => OpenFile(_reportPath), () => _reportPath is not null);
    }

    public ActionCardViewModel FullCard { get; }
    public ObservableCollection<ActionCardViewModel> Cards { get; }
    public ObservableCollection<CheckGroup> Groups { get; } = new();
    public ICommand OpenReportCommand { get; }

    public string? Summary { get => _summary; private set { if (Set(ref _summary, value)) OnPropertyChanged(nameof(HasResults)); } }
    public bool HasResults => _summary is not null;
    public bool HasReport => _reportPath is not null;

    public void SetOutcome(DiagnosticOutcome o, string? reportPath)
    {
        Groups.Clear();
        foreach (var g in o.Checks.GroupBy(c => c.Category))
            Groups.Add(new CheckGroup(g.Key, g.OrderByDescending(c => c.Status).Select(c => new CheckRow(c)).ToList()));
        int problems = o.Checks.Count(c => c.Status == CheckStatus.Probleme);
        int warnings = o.Checks.Count(c => c.Status == CheckStatus.Attention);
        Summary = $"Diagnostic du {DateTime.Now:dd/MM/yyyy à HH:mm} · note {o.Score.Total}/100 ({o.Score.Grade}) · {problems} problème(s), {warnings} point(s) d'attention, {o.Checks.Count(c => c.Status == CheckStatus.Ok)} point(s) en ordre.";
        _reportPath = reportPath;
        OnPropertyChanged(nameof(HasReport));
        CommandManager.InvalidateRequerySuggested();
    }

    public Task RefreshAsync() => Task.WhenAll(Cards.Select(c => c.RefreshStateAsync()));

    public static void OpenFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { DialogService.Inform("Ouverture impossible", ex.Message, DialogKind.Error); }
    }
}

// ============================================================================
// Note du PC
// ============================================================================

public sealed record ScoreCategoryRow(string Name, string Points, double Percent, string Kind, string Details);

public sealed class ScoreViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private PcScoreResult? _score;

    public ScoreViewModel(MainViewModel main)
    {
        _main = main;
        RunCard = main.Card(PcDiagnosticActions.FullDiagnosticId);
        GoToTestsCommand = new RelayCommand(() => _main.CurrentPageKey = "tests");
        Refresh();
    }

    public ActionCardViewModel RunCard { get; }
    public ICommand GoToTestsCommand { get; }
    public ObservableCollection<ScoreCategoryRow> Categories { get; } = new();
    public ObservableCollection<string> Recommendations { get; } = new();

    public bool HasScore => _score is not null;
    public bool NoScore => _score is null;
    public int Total => _score?.Total ?? 0;
    public string Grade => _score?.Grade ?? string.Empty;
    public string Comment => _score?.Comment ?? string.Empty;
    public string Kind => Total >= 85 ? "ok" : Total >= 70 ? "info" : Total >= 50 ? "warn" : "error";
    public string DateText => _score is null ? string.Empty : $"Calculée le {_score.Date:dd/MM/yyyy à HH:mm}";
    public bool EstimatedPerformance => _score is { UsedBenchmarks: false };
    public bool HasRecommendations => Recommendations.Count > 0;
    /// <summary>Angle de l'arc de la jauge (0 à 360°).</summary>
    public double Angle => Total * 3.6;

    public void Refresh()
    {
        _score = new ScoreStore(_main.Services.Paths).Load(_main.MachineName);
        Categories.Clear();
        Recommendations.Clear();
        if (_score is not null)
        {
            foreach (var c in _score.Categories)
            {
                if (c.Max <= 0) continue;
                var kind = c.Percent >= 80 ? "ok" : c.Percent >= 50 ? "warn" : "error";
                Categories.Add(new ScoreCategoryRow(c.Name, $"{c.Points.ToString("0.#", CultureInfo.GetCultureInfo("fr-FR"))} / {c.Max:0}", c.Percent, kind, string.Join("\n", c.Details)));
            }
            foreach (var r in _score.Recommendations) Recommendations.Add(r);
        }
        foreach (var p in new[] { nameof(HasScore), nameof(NoScore), nameof(Total), nameof(Grade), nameof(Comment), nameof(Kind), nameof(DateText), nameof(EstimatedPerformance), nameof(HasRecommendations), nameof(Angle) })
            OnPropertyChanged(p);
    }
}

// ============================================================================
// Matériel et capteurs
// ============================================================================

public sealed class SensorLine : ObservableObject
{
    private string _value = "—";
    private string _range = string.Empty;
    private string _kind = "text";

    public SensorLine(string name, string type)
    {
        Name = name;
        Type = type;
    }

    public string Name { get; }
    public string Type { get; }
    public string Value { get => _value; set => Set(ref _value, value); }
    public string Range { get => _range; set => Set(ref _range, value); }
    /// <summary>« text », « warn » ou « error » (températures élevées).</summary>
    public string Kind { get => _kind; set => Set(ref _kind, value); }
}

public sealed class SensorSection
{
    public SensorSection(string title) => Title = title;
    public string Title { get; }
    public ObservableCollection<SensorLine> Lines { get; } = new();
}

public sealed class SensorGroup
{
    public SensorGroup(string title, string kind)
    {
        Title = title;
        Kind = kind;
    }

    public string Title { get; }
    public string Kind { get; }
    public string KindLabel => Kind switch { "cpu" => "Processeur", "gpu" => "Carte graphique", "ram" => "Mémoire", "battery" => "Batterie", _ => "Carte mère" };
    public ObservableCollection<SensorSection> Sections { get; } = new();
}

public sealed class SensorsViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly DispatcherTimer _timer;
    private readonly Dictionary<string, SensorLine> _lines = new();
    private bool _reading;
    private string _status = "Ouverture des capteurs…";
    private bool _cpuTempMissing;

    public SensorsViewModel(MainViewModel main)
    {
        _main = main;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += async (_, _) => await TickAsync();
        InstallPawnIoCommand = new RelayCommand(InstallPawnIo);
        RetryCommand = new AsyncCommand(async () => { _main.Services.Sensors.Reset(); Groups.Clear(); _lines.Clear(); await StartAsync(); });
    }

    public ObservableCollection<SensorGroup> Groups { get; } = new();
    public ICommand InstallPawnIoCommand { get; }
    public ICommand RetryCommand { get; }
    public string Status { get => _status; private set => Set(ref _status, value); }

    /// <summary>Températures du processeur absentes : pilote PawnIO manquant (le plus souvent).</summary>
    public bool CpuTempMissing { get => _cpuTempMissing; private set => Set(ref _cpuTempMissing, value); }
    public bool PawnIoInstalled => SensorService.PawnIoInstalled;
    public string PawnIoText => PawnIoInstalled
        ? "Le pilote PawnIO est installé mais ne renvoie pas de température : redémarrez le PC, ou ce processeur n'est pas pris en charge."
        : "Les températures du processeur demandent le pilote PawnIO (gratuit, signé par Microsoft, utilisé par LibreHardwareMonitor). AtelierPC ne l'installe jamais sans votre accord ; il se désinstalle depuis Paramètres › Applications.";

    public async Task StartAsync()
    {
        Status = "Ouverture des capteurs…";
        var ok = await _main.Services.Sensors.EnsureOpenAsync();
        if (!ok)
        {
            Status = _main.Services.Sensors.Error ?? "Capteurs indisponibles.";
            return;
        }
        await TickAsync();
        _timer.Start();
    }

    public void Stop() => _timer.Stop();

    private async Task TickAsync()
    {
        if (_reading) return;
        _reading = true;
        try
        {
            var samples = await Task.Run(() => _main.Services.Sensors.Read());
            Apply(samples);
            Status = $"Relevé toutes les secondes · {samples.Count} capteurs · {DateTime.Now:HH:mm:ss}";
            CpuTempMissing = _main.Services.Sensors.CpuTemperature is null && samples.Any(s => s.HardwareKind == "cpu");
            OnPropertyChanged(nameof(PawnIoInstalled));
            OnPropertyChanged(nameof(PawnIoText));
        }
        catch (Exception ex)
        {
            Status = $"Lecture des capteurs interrompue : {ex.Message}";
            _timer.Stop();
        }
        finally
        {
            _reading = false;
        }
    }

    private void Apply(IReadOnlyList<SensorSample> samples)
    {
        foreach (var s in samples)
        {
            if (!_lines.TryGetValue(s.Id, out var line))
            {
                var group = Groups.FirstOrDefault(g => g.Title == s.Hardware);
                if (group is null)
                {
                    group = new SensorGroup(s.Hardware, s.HardwareKind);
                    int index = 0;
                    while (index < Groups.Count && Order(Groups[index].Kind) <= Order(s.HardwareKind)) index++;
                    Groups.Insert(index, group);
                }
                var title = SensorService.TypeLabel(s.Type);
                var section = group.Sections.FirstOrDefault(x => x.Title == title);
                if (section is null) group.Sections.Add(section = new SensorSection(title));
                line = new SensorLine(s.Name, s.Type);
                section.Lines.Add(line);
                _lines[s.Id] = line;
            }
            line.Value = SensorService.Format(s.Type, s.Value);
            line.Range = s.Min is null && s.Max is null ? string.Empty : $"{SensorService.Format(s.Type, s.Min)} → {SensorService.Format(s.Type, s.Max)}";
            line.Kind = s.Type == "Temperature" && s.Value is float t ? t >= 90 ? "error" : t >= 80 ? "warn" : "text" : "text";
        }
    }

    private static int Order(string kind) => kind switch { "cpu" => 0, "gpu" => 1, "ram" => 2, "board" => 3, _ => 4 };

    private void InstallPawnIo()
    {
        var setup = Path.Combine(_main.Services.Paths.Root, "Outils", "PawnIO", "PawnIO_setup.exe");
        if (File.Exists(setup))
        {
            if (!DialogService.Confirm("Installer le pilote PawnIO",
                    "PawnIO est un pilote qui permet de lire les températures et fréquences du processeur. Il reste installé sur ce PC jusqu'à sa désinstallation (Paramètres › Applications › PawnIO).\n\nLancer son installation ?",
                    "Installer", DialogKind.Warning)) return;
            try
            {
                Process.Start(new ProcessStartInfo(setup) { UseShellExecute = true })?.Dispose();
                _main.Services.Logger.Write(LogLevel.Warn, "Capteurs", "Installation du pilote PawnIO lancée par le technicien.");
                DialogService.Inform("PawnIO", "Une fois l'installation terminée, cliquez sur « Relire les capteurs ».");
            }
            catch (Exception ex)
            {
                DialogService.Inform("Installation impossible", ex.Message, DialogKind.Error);
            }
            return;
        }
        if (!DialogService.Confirm("PawnIO absent de la clé",
                $"L'installateur n'est pas sur la clé ({setup}).\n\nOuvrir le site officiel pawnio.eu pour le télécharger ?", "Ouvrir le site")) return;
        try { Process.Start(new ProcessStartInfo("https://pawnio.eu") { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { DialogService.Inform("Ouverture impossible", ex.Message, DialogKind.Error); }
    }
}

// ============================================================================
// Tests et benchmarks
// ============================================================================

public sealed record BenchLine(string Title, string Value, string Detail);

public sealed class TestsViewModel : ObservableObject
{
    private readonly MainViewModel _main;

    public TestsViewModel(MainViewModel main)
    {
        _main = main;
        Cards = new ObservableCollection<ActionCardViewModel>(main.CardsFor(AppPage.Tests));
        var stress = main.Card(GpuBenchmark.StressId);
        StressCommand = new AsyncCommand(p => _main.RunActionAsync(stress, false, new ActionInputs { DurationMinutes = p is string s && int.TryParse(s, out var m) ? m : 5 }), _ => !_main.IsBusy);
        RunAllCommand = new AsyncCommand(RunAllAsync, () => !_main.IsBusy);
        Refresh();
    }

    public ObservableCollection<ActionCardViewModel> Cards { get; }
    public ObservableCollection<BenchLine> Results { get; } = new();
    public ICommand StressCommand { get; }
    public ICommand RunAllCommand { get; }
    public bool HasResults => Results.Count > 0;

    private async Task RunAllAsync()
    {
        foreach (var id in new[] { BenchActions.CpuId, BenchActions.RamId, BenchActions.DiskId, GpuBenchmark.BenchId })
        {
            var card = _main.Card(id);
            await _main.RunActionAsync(card, false, null);
            if (card.LastResultKind is "error" or "none") break;
        }
    }

    public void Refresh()
    {
        var b = new BenchStore(_main.Services.Paths).Load(_main.MachineName);
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        Results.Clear();
        if (b.Cpu is { } c)
            Results.Add(new BenchLine("Processeur", $"{c.SingleThread.ToString("N0", fr)} / {c.MultiThread.ToString("N0", fr)} pts",
                $"un cœur / {c.Threads} threads · référence ≈ {PcScoreCalculator.CpuSingleReference:N0} / {PcScoreCalculator.CpuMultiReference:N0} · {c.Date:dd/MM HH:mm}"));
        if (b.Ram is { } r)
            Results.Add(new BenchLine("Mémoire", $"{r.CopyGBps.ToString("0.0", fr)} Go/s", $"copie · temps d'accès {r.LatencyNs:0} ns · {r.Date:dd/MM HH:mm}"));
        if (b.Disk is { } d)
            Results.Add(new BenchLine("Disque système", $"{d.SeqReadMBps.ToString("N0", fr)} Mo/s",
                $"lecture · écriture {d.SeqWriteMBps.ToString("N0", fr)} Mo/s · 4 Ko : {d.Random4kReadIops.ToString("N0", fr)} IOPS ({d.Random4kReadIopsQd32.ToString("N0", fr)} à 32 requêtes) · {d.Date:dd/MM HH:mm}"));
        if (b.Gpu is { } g)
            Results.Add(new BenchLine("Carte graphique", $"{g.Gflops.ToString("N0", fr)} GFLOPS",
                $"{g.Adapter}{(g.MaxTemperatureC is double t ? $" · {t:0} °C max" : "")} · {g.Date:dd/MM HH:mm}"));
        OnPropertyChanged(nameof(HasResults));
    }
}

// ============================================================================
// Récupération : santé SMART, analyses de surface et sauvetage
// ============================================================================

public sealed record SmartAttributeRow(string Id, string Name, string Value, string Worst, string Threshold, string Raw, string Kind);

public sealed class SmartDiskRow
{
    public SmartDiskRow(DiskHealthEntry e)
    {
        Title = e.Title;
        var s = e.Smart;
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        Health = e.Evaluation.HealthLabel;
        Kind = e.Evaluation.Health switch { DiskHealth.Bon => "ok", DiskHealth.Prudence => "warn", DiskHealth.Mauvais => "error", _ => "info" };
        var parts = new List<string> { s.MediaLabel };
        if (e.Evaluation.LifePercent is int l) parts.Add($"durée de vie {l} %");
        if (s.TemperatureC is int t) parts.Add($"{t} °C");
        if (s.PowerOnHours is long h) parts.Add($"{h.ToString("N0", fr)} h d'utilisation");
        if (e.Evaluation.TerabytesWritten is double tb) parts.Add($"{tb.ToString("0.0", fr)} To écrits");
        Summary = string.Join(" · ", parts);
        Reasons = e.Evaluation.Reasons.Count == 0 ? "Aucun signe d'usure anormale." : string.Join("\n", e.Evaluation.Reasons);
        Advice = string.Join(" ", e.Evaluation.Advice);
        Attributes = s.Attributes.Select(a => new SmartAttributeRow(a.Id.ToString(CultureInfo.InvariantCulture), a.FrenchName, a.Value.ToString(CultureInfo.InvariantCulture),
            a.Worst.ToString(CultureInfo.InvariantCulture), a.Threshold.ToString(CultureInfo.InvariantCulture), a.RawText,
            a.BelowThreshold ? "error" : a.Id is 5 or 197 or 198 && a.Raw > 0 ? "warn" : "text")).ToList();
        if (s.Nvme is { } n)
        {
            Attributes = new List<SmartAttributeRow>
            {
                new("—", "Avertissement critique", n.CriticalWarning == 0 ? "Aucun" : SmartEvaluator.DescribeCriticalWarning(n.CriticalWarning), "", "", "", n.CriticalWarning == 0 ? "text" : "error"),
                new("—", "Réserve disponible", $"{n.AvailableSpare} %", "", $"{n.SpareThreshold} %", "", n.AvailableSpare < n.SpareThreshold ? "error" : "text"),
                new("—", "Usure", $"{n.PercentageUsed} %", "", "", "", n.PercentageUsed >= 90 ? "warn" : "text"),
                new("—", "Erreurs de données", n.MediaErrors.ToString("N0", fr), "", "", "", n.MediaErrors > 0 ? "warn" : "text"),
                new("—", "Arrêts brutaux", n.UnsafeShutdowns.ToString("N0", fr), "", "", "", "text"),
                new("—", "Données écrites", $"{n.TerabytesWritten.ToString("0.0", fr)} To", "", "", "", "text"),
                new("—", "Données lues", $"{n.TerabytesRead.ToString("0.0", fr)} To", "", "", "", "text"),
            };
        }
    }

    public string Title { get; }
    public string Health { get; }
    public string Kind { get; }
    public string Summary { get; }
    public string Reasons { get; }
    public string Advice { get; }
    public bool HasAdvice => !string.IsNullOrWhiteSpace(Advice);
    public IReadOnlyList<SmartAttributeRow> Attributes { get; }
}
