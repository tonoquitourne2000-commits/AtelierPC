using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Diagnostics;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Dialogs;
using AtelierPC.Services;

namespace AtelierPC.ViewModels;

/// <summary>Choix d'une liste déroulante (libellé affiché, valeur).</summary>
public sealed record Choice<T>(string Label, T Value)
{
    public override string ToString() => Label;
}

/// <summary>Motif mémoire cochable du test d'erreurs.</summary>
public sealed class PatternChoice(int index, string name, bool active) : ObservableObject
{
    private bool _active = active;
    public int Index { get; } = index;
    public string Name { get; } = name;
    public bool Active { get => _active; set => Set(ref _active, value); }
}

/// <summary>Lecteur proposé pour le test du disque.</summary>
public sealed record DriveChoice(string Letter, string Label);

/// <summary>Ligne de résultat d'une carte de composant (date, type de test, valeur, état).</summary>
public sealed record TestLine(string Kind, string Value, string Detail, string State)
{
    /// <summary>« ok », « warn », « error » ou « muted ».</summary>
    public string StateKind { get; init; } = "muted";
}

/// <summary>
/// Page Tests : une carte par composant (processeur, carte graphique, mémoire, stockage) avec mesure de
/// performance, test de stabilité vérifié, suivi en direct et derniers résultats, plus un test combiné.
/// Les mesures de débit ne sont jamais présentées comme une recherche d'erreurs.
/// </summary>
public sealed class TestsViewModel : ObservableObject
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
    private readonly MainViewModel _main;
    private int _load = 100;
    private int _limit = 85;
    private Choice<int> _duration;
    private Choice<int> _core;
    private AdapterChoice? _adapter;
    private bool _largeGpuBuffer;
    private string _amount = "50 %";
    private int _passes = 1;
    private bool _stopOnFirstError = true;
    private DriveChoice? _drive;
    private bool _combinedCpu = true, _combinedRam = true, _combinedGpu;
    private string _ramInfo = string.Empty;
    private string _gpuMessage = string.Empty;

    public TestsViewModel(MainViewModel main)
    {
        _main = main;
        Cards = new ObservableCollection<ActionCardViewModel>(); // compatibilité : les mesures sont dans les cartes de composants
        Durations =
        [
            new("1 minute (rapide)", 1), new("5 minutes", 5), new("10 minutes", 10), new("20 minutes (standard)", 20),
            new("1 heure", 60), new("2 heures (approfondi)", 120), new("Jusqu'à l'arrêt manuel", 0),
        ];
        _duration = Durations[3];
        Cores = [new("Tous les cœurs", -1), .. Enumerable.Range(0, Environment.ProcessorCount).Select(i => new Choice<int>($"Cœur logique {i} seul", i))];
        _core = Cores[0];
        Patterns = new ObservableCollection<PatternChoice>(Stability.PatternNames.Select((n, i) => new PatternChoice(i, n, true)));
        AmountPresets = ["25 %", "50 %", "75 %", "Maximum", "1024", "4096"];

        bool Free() => !_main.IsBusy;
        CpuBenchCommand = new AsyncCommand(() => _main.RunActionAsync(_main.Card(BenchActions.CpuId), false, null), Free);
        RamBenchCommand = new AsyncCommand(() => _main.RunActionAsync(_main.Card(BenchActions.RamId), false, null), Free);
        GpuBenchCommand = new AsyncCommand(() => _main.RunActionAsync(_main.Card(GpuBenchmark.BenchId), false, null), Free);
        GpuHeatCommand = new AsyncCommand(p => _main.RunActionAsync(_main.Card(GpuBenchmark.StressId), false,
            new ActionInputs { DurationMinutes = p is string s && int.TryParse(s, out var m) ? m : 5 }), _ => Free());
        DiskBenchCommand = new AsyncCommand(() => _main.RunActionAsync(_main.Card(BenchActions.DiskId), false,
            new ActionInputs { BenchDrive = _drive is null || _drive.Letter == SystemDrive ? null : _drive.Letter }), () => Free() && _drive is not null);
        SmartCommand = new AsyncCommand(() => _main.RunActionAsync(_main.Card(DiskActions.SmartId), false, null), Free);
        SurfaceCommand = new RelayCommand(() => _main.CurrentPageKey = "recuperation");
        CpuStabilityCommand = new AsyncCommand(() => RunStabilityAsync(cpu: true, ram: false, gpu: null, "Stabilité du processeur"), Free);
        RamStabilityCommand = new AsyncCommand(() => RunStabilityAsync(cpu: false, ram: true, gpu: null, "Recherche d'erreurs mémoire"), Free);
        GpuStabilityCommand = new AsyncCommand(() => RunStabilityAsync(cpu: false, ram: false, gpu: _adapter, "Stabilité de la carte graphique"), () => Free() && _adapter is not null);
        CombinedCommand = new AsyncCommand(() => RunStabilityAsync(_combinedCpu, _combinedRam, _combinedGpu ? _adapter : null, "Test combiné"),
            () => Free() && (_combinedCpu || _combinedRam || (_combinedGpu && _adapter is not null)));
        RunAllCommand = new AsyncCommand(RunAllAsync, Free);
        MemoryDiagnosticCommand = new RelayCommand(StartWindowsMemoryDiagnostic);
        RefreshCommand = new RelayCommand(Refresh);

        _main.PropertyChanged += OnMainChanged;
        LoadAdapters();
        LoadDrives();
        Refresh();
    }

    private static string SystemDrive => (Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\").TrimEnd('\\');

    // --- Commandes -----------------------------------------------------------------------

    public ObservableCollection<ActionCardViewModel> Cards { get; }
    public ICommand CpuBenchCommand { get; }
    public ICommand RamBenchCommand { get; }
    public ICommand GpuBenchCommand { get; }
    public ICommand GpuHeatCommand { get; }
    public ICommand DiskBenchCommand { get; }
    public ICommand SmartCommand { get; }
    public ICommand SurfaceCommand { get; }
    public ICommand CpuStabilityCommand { get; }
    public ICommand RamStabilityCommand { get; }
    public ICommand GpuStabilityCommand { get; }
    public ICommand CombinedCommand { get; }
    public ICommand RunAllCommand { get; }
    public ICommand MemoryDiagnosticCommand { get; }
    public ICommand RefreshCommand { get; }
    /// <summary>Compatibilité avec l'ancienne page : test de chauffe de la carte graphique.</summary>
    public ICommand StressCommand => GpuHeatCommand;

    public MainViewModel Main => _main;

    // --- Réglages communs aux tests de stabilité -------------------------------------------

    public IReadOnlyList<Choice<int>> Durations { get; }
    public Choice<int> Duration { get => _duration; set => Set(ref _duration, value ?? Durations[3]); }
    /// <summary>Charge visée (20 à 100 %), réduite automatiquement à l'approche du seuil de température.</summary>
    public int Load { get => _load; set => Set(ref _load, Math.Clamp(value, 20, 100)); }
    /// <summary>Seuil de température (60 à 95 °C) : arrêt immédiat au-delà.</summary>
    public int Limit { get => _limit; set => Set(ref _limit, Math.Clamp(value, 60, 95)); }

    public IReadOnlyList<Choice<int>> Cores { get; }
    public Choice<int> Core { get => _core; set => Set(ref _core, value ?? Cores[0]); }

    public ObservableCollection<AdapterChoice> Adapters { get; } = new();
    public AdapterChoice? Adapter { get => _adapter; set { if (Set(ref _adapter, value)) CommandManager.InvalidateRequerySuggested(); } }
    public bool LargeGpuBuffer { get => _largeGpuBuffer; set => Set(ref _largeGpuBuffer, value); }
    public string GpuMessage { get => _gpuMessage; private set => Set(ref _gpuMessage, value); }

    public IReadOnlyList<string> AmountPresets { get; }
    /// <summary>Quantité de mémoire à tester : pourcentage de la mémoire libre (« 50 % ») ou Mio (« 4096 »).</summary>
    public string Amount { get => _amount; set { if (Set(ref _amount, value ?? "50 %")) OnPropertyChanged(nameof(AmountPreview)); } }
    public int Passes { get => _passes; set => Set(ref _passes, Math.Clamp(value, 0, 100)); }
    public bool StopOnFirstError { get => _stopOnFirstError; set => Set(ref _stopOnFirstError, value); }
    public ObservableCollection<PatternChoice> Patterns { get; }
    public string RamInfo { get => _ramInfo; private set => Set(ref _ramInfo, value); }

    /// <summary>Quantité réellement testée avec la mémoire libre actuelle.</summary>
    public string AmountPreview
    {
        get
        {
            try
            {
                var (_, free) = StressRunner.PhysicalMemory();
                var mib = Stability.MemoryMiB(free, _amount);
                return $"{mib.ToString("N0", Fr)} Mio seront testés sur {free.ToString("N0", Fr)} Mio libres (2 Gio et 10 % restent réservés à Windows).";
            }
            catch (ArgumentException ex)
            {
                return $"{ex.Message} Indiquez « 50 % », « Maximum » ou un nombre de Mio.";
            }
            catch (IOException ex)
            {
                return ex.Message;
            }
        }
    }

    public ObservableCollection<DriveChoice> Drives { get; } = new();
    public DriveChoice? Drive { get => _drive; set { if (Set(ref _drive, value)) CommandManager.InvalidateRequerySuggested(); } }

    public bool CombinedCpu { get => _combinedCpu; set => Set(ref _combinedCpu, value); }
    public bool CombinedRam { get => _combinedRam; set => Set(ref _combinedRam, value); }
    public bool CombinedGpu { get => _combinedGpu; set => Set(ref _combinedGpu, value); }

    // --- Résultats ---------------------------------------------------------------------------

    public ObservableCollection<TestLine> CpuLines { get; } = new();
    public ObservableCollection<TestLine> GpuLines { get; } = new();
    public ObservableCollection<TestLine> RamLines { get; } = new();
    public ObservableCollection<TestLine> DiskLines { get; } = new();
    public string CpuState { get; private set; } = "muted";
    public string GpuState { get; private set; } = "muted";
    public string RamState { get; private set; } = "muted";
    public string DiskState { get; private set; } = "muted";
    public string CpuVerdict { get; private set; } = "Non testé";
    public string GpuVerdict { get; private set; } = "Non testé";
    public string RamVerdict { get; private set; } = "Non testé";
    public string DiskVerdict { get; private set; } = "Non testé";
    public string CpuName => _main.System?.CpuName ?? "Processeur";
    public string RamSize => _main.System?.RamGb is double g ? $"{g.ToString("0.#", Fr)} Go installés" : string.Empty;

    // --- Suivi en direct ---------------------------------------------------------------------

    public StressSnapshot? Live => _main.StressLive;
    public bool LiveVisible => _main.StressLive is not null;
    public bool StressRunning => _main.IsStressRunning;
    public string LiveSummary => _main.StressResult;

    /// <summary>Courbe de la température maximale (0 à 110 °C) des derniers échantillons, pour une Polyline 360 × 90.</summary>
    public PointCollection Curve
    {
        get
        {
            var pts = new PointCollection();
            var c = _main.StressLive?.Curve ?? Array.Empty<double>();
            if (c.Count < 2) return pts;
            double step = 360.0 / Math.Max(1, c.Count - 1);
            for (int i = 0; i < c.Count; i++) pts.Add(new Point(i * step, 90 - Math.Clamp(c[i], 0, 110) / 110 * 90));
            pts.Freeze();
            return pts;
        }
    }

    public double LimitLineY => 90 - Math.Clamp(_limit, 0, 110) / 110.0 * 90;

    private void OnMainChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.StressLive))
        {
            OnPropertyChanged(nameof(Live));
            OnPropertyChanged(nameof(LiveVisible));
            OnPropertyChanged(nameof(Curve));
            OnPropertyChanged(nameof(StressRunning));
            if (_main.StressLive is { RamTotalMiB: > 0 } s)
                RamInfo = $"Mémoire : {s.RamTotalMiB.ToString("N0", Fr)} Mio au total · {s.RamFreeMiB.ToString("N0", Fr)} Mio libres pendant le test";
        }
        else if (e.PropertyName is nameof(MainViewModel.StressResult)) OnPropertyChanged(nameof(LiveSummary));
        else if (e.PropertyName is nameof(MainViewModel.IsStressRunning)) OnPropertyChanged(nameof(StressRunning));
        else if (e.PropertyName is nameof(MainViewModel.System)) { OnPropertyChanged(nameof(CpuName)); OnPropertyChanged(nameof(RamSize)); }
    }

    // --- Lancement ---------------------------------------------------------------------------

    private async Task RunStabilityAsync(bool cpu, bool ram, AdapterChoice? gpu, string title)
    {
        var patterns = Patterns.Where(p => p.Active).Select(p => p.Index).ToArray();
        if (ram && patterns.Length == 0)
        {
            DialogService.Inform(title, "Cochez au moins un motif mémoire.");
            return;
        }
        if (ram)
        {
            try
            {
                var (_, free) = StressRunner.PhysicalMemory();
                Stability.MemoryMiB(free, _amount);
            }
            catch (Exception ex) when (ex is ArgumentException or IOException)
            {
                DialogService.Inform(title, $"{ex.Message}\n\nIndiquez un pourcentage de la mémoire libre (« 50 % »), « Maximum » ou un nombre de Mio (« 4096 »).");
                return;
            }
        }
        var plan = new StressPlan(cpu, ram, gpu, _largeGpuBuffer, _duration.Value, _load, cpu ? _core.Value : -1,
            _amount, _passes, patterns.Length == 0 ? [0] : patterns, _stopOnFirstError, _limit, null);
        await _main.RunStressAsync(plan, title);
        Refresh();
    }

    private async Task RunAllAsync()
    {
        if (!DialogService.Confirm("Toutes les mesures de performance",
                "Processeur, mémoire (débit), disque système puis carte graphique : environ 2 minutes. Les tests de stabilité ne sont pas inclus.", "Lancer"))
            return;
        foreach (var id in new[] { BenchActions.CpuId, BenchActions.RamId, BenchActions.DiskId, GpuBenchmark.BenchId })
        {
            var r = await _main.RunActionAsync(_main.Card(id), false, null, confirmed: true);
            if (r is null || r.Status is ActionStatus.Echec or ActionStatus.Annule) break;
        }
        Refresh();
    }

    private void StartWindowsMemoryDiagnostic()
    {
        if (!DialogService.Confirm("Diagnostic de la mémoire Windows",
                "Ouvre l'outil de Microsoft : il propose de redémarrer maintenant ou au prochain démarrage pour tester toute la mémoire, hors de Windows. Le résultat s'affiche à la reconnexion (journal Système, source MemoryDiagnostics-Results).",
                "Ouvrir l'outil"))
            return;
        try
        {
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "mdsched.exe")) { UseShellExecute = true })?.Dispose();
            _main.Services.Logger.Write(LogLevel.Info, "Diagnostic de la mémoire Windows", "Outil mdsched.exe ouvert.");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or FileNotFoundException)
        {
            DialogService.Inform("Diagnostic de la mémoire Windows", $"Ouverture impossible : {ex.Message}", DialogKind.Error);
        }
    }

    // --- Chargement des listes ---------------------------------------------------------------

    private void LoadAdapters()
    {
        Adapters.Clear();
        try
        {
            foreach (var a in VerifiedGpu.List()) Adapters.Add(a);
            GpuMessage = Adapters.Count == 0 ? "Aucune carte graphique matérielle DirectX 11 détectée." : string.Empty;
        }
        catch (Exception ex) // DirectX absent ou pilote en erreur : la carte reste testable par la mesure simple

        {
            GpuMessage = $"Cartes graphiques non lisibles (DirectX) : {ex.Message}";
        }
        Adapter = Adapters.FirstOrDefault();
    }

    private void LoadDrives()
    {
        Drives.Clear();
        try
        {
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (!d.IsReady || d.DriveType is not (DriveType.Fixed or DriveType.Removable)) continue;
                    var letter = d.Name.TrimEnd('\\');
                    var sys = letter.Equals(SystemDrive, StringComparison.OrdinalIgnoreCase);
                    var name = string.IsNullOrWhiteSpace(d.VolumeLabel) ? (d.DriveType == DriveType.Removable ? "Amovible" : "Disque local") : d.VolumeLabel;
                    Drives.Add(new DriveChoice(letter, $"{letter} · {name}{(sys ? " (Windows)" : "")} · {Gb(d.AvailableFreeSpace)} libres sur {Gb(d.TotalSize)}"));
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        catch (IOException) { }
        Drive = Drives.FirstOrDefault(d => d.Letter.Equals(SystemDrive, StringComparison.OrdinalIgnoreCase)) ?? Drives.FirstOrDefault();
    }

    private static string Gb(long bytes) => $"{(bytes / 1e9).ToString("N0", Fr)} Go";

    // --- Résultats enregistrés ----------------------------------------------------------------

    public void Refresh()
    {
        var b = new BenchStore(_main.Services.Paths).Load(_main.MachineName);

        CpuLines.Clear();
        if (b.Cpu is { } c)
            CpuLines.Add(new TestLine("Performance", $"{c.SingleThread.ToString("N0", Fr)} pts sur 1 cœur · {c.MultiThread.ToString("N0", Fr)} pts sur {c.Threads} threads",
                $"Référence ≈ {PcScoreCalculator.CpuSingleReference:N0} / {PcScoreCalculator.CpuMultiReference:N0} · {c.Date:dd/MM/yyyy HH:mm}", "Mesuré") { StateKind = "ok" });
        if (b.CpuStability is { } cs) CpuLines.Add(Stab("Stabilité vérifiée", cs));
        (CpuState, CpuVerdict) = Verdict(b.Cpu is not null, b.CpuStability);

        GpuLines.Clear();
        if (b.Gpu is { } g)
            GpuLines.Add(new TestLine("Performance", $"{g.Gflops.ToString("N0", Fr)} GFLOPS", $"{g.Adapter}{(g.MaxTemperatureC is double t ? $" · {t:0} °C max" : "")} · {g.Date:dd/MM/yyyy HH:mm}",
                g.MaxTemperatureC is >= 85 ? "Chaud" : "Mesuré") { StateKind = g.MaxTemperatureC is >= 85 ? "warn" : "ok" });
        if (b.GpuStability is { } gs) GpuLines.Add(Stab("Stabilité vérifiée", gs));
        (GpuState, GpuVerdict) = Verdict(b.Gpu is not null, b.GpuStability);

        RamLines.Clear();
        if (b.Ram is { } r)
            RamLines.Add(new TestLine("Débit (vitesse)", $"{r.CopyGBps.ToString("0.0", Fr)} Go/s · temps d'accès {r.LatencyNs:0} ns",
                $"Ne recherche pas d'erreurs · {r.Date:dd/MM/yyyy HH:mm}", "Mesuré") { StateKind = "ok" });
        if (b.RamStability is { } rs) RamLines.Add(Stab("Recherche d'erreurs", rs));
        (RamState, RamVerdict) = Verdict(b.Ram is not null, b.RamStability);
        if (b.Ram is not null && b.RamStability is null) RamVerdict = "Débit mesuré · erreurs non recherchées";
        try
        {
            var (total, free) = StressRunner.PhysicalMemory();
            RamInfo = $"Mémoire : {total.ToString("N0", Fr)} Mio au total · {(total - free).ToString("N0", Fr)} Mio utilisés · {free.ToString("N0", Fr)} Mio disponibles";
        }
        catch (IOException) { RamInfo = string.Empty; }

        DiskLines.Clear();
        var smart = DiskActions.LoadSummary(_main.Services.Paths, _main.MachineName);
        var diskState = "muted";
        if (smart is not null)
        {
            foreach (var d in smart.Disks)
            {
                var kind = d.Health switch { DiskHealth.Bon => "ok", DiskHealth.Prudence => "warn", DiskHealth.Mauvais => "error", _ => "muted" };
                DiskLines.Add(new TestLine($"SMART · {d.Model}{(d.IsSystem ? " (Windows)" : "")}",
                    $"{d.Media}{(d.LifePercent is int l ? $" · durée de vie {l} %" : "")}{(d.TemperatureC is int t ? $" · {t} °C" : "")}",
                    (d.Reasons.Count > 0 ? string.Join(" ; ", d.Reasons) + " · " : "") + $"{smart.Date:dd/MM/yyyy HH:mm}",
                    d.Health switch { DiskHealth.Bon => "Bon", DiskHealth.Prudence => "Prudence", DiskHealth.Mauvais => "Mauvais", _ => "Inconnu" }) { StateKind = kind });
                diskState = Worst(diskState, kind);
            }
        }
        if (b.Disk is { } dk)
        {
            DiskLines.Add(new TestLine($"Lecture / écriture · {Path.GetPathRoot(dk.Target)?.TrimEnd('\\')}",
                $"Lecture {dk.SeqReadMBps.ToString("N0", Fr)} Mo/s · écriture {dk.SeqWriteMBps.ToString("N0", Fr)} Mo/s",
                $"4 Ko aléatoire : {dk.Random4kReadIops.ToString("N0", Fr)} IOPS en lecture ({dk.Random4kReadIopsQd32.ToString("N0", Fr)} à 32 requêtes), {dk.Random4kWriteIops.ToString("N0", Fr)} en écriture · {dk.Date:dd/MM/yyyy HH:mm}",
                "Mesuré") { StateKind = "ok" });
            diskState = Worst(diskState, "ok");
        }
        DiskState = diskState;
        DiskVerdict = (smart, b.Disk) switch
        {
            (null, null) => "Non testé",
            _ => diskState switch { "error" => "Disque défaillant ou à risque", "warn" => "Disque à surveiller", "ok" => smart is null ? "Débits mesurés · SMART non lu" : "Aucune anomalie détectée", _ => "Données SMART incomplètes" },
        };

        foreach (var n in new[] { nameof(CpuState), nameof(CpuVerdict), nameof(GpuState), nameof(GpuVerdict), nameof(RamState), nameof(RamVerdict), nameof(DiskState), nameof(DiskVerdict), nameof(AmountPreview) })
            OnPropertyChanged(n);
    }

    private static string Worst(string a, string b)
    {
        static int Rank(string k) => k switch { "error" => 3, "warn" => 2, "ok" => 1, _ => 0 };
        return Rank(b) > Rank(a) ? b : a;
    }

    private static TestLine Stab(string kind, StabilityResult s)
    {
        var state = s.Errors > 0 ? "error" : s.Status switch { "Reussi" => "ok", "Echec" => "error", _ => "warn" };
        var label = s.Errors > 0 ? $"{s.Errors:N0} erreur(s)" : state switch { "ok" => "Aucune erreur", "error" => "Échec", _ => "Incomplet" };
        var temp = s.MaxTemperatureC is double t ? $" · {t:0} °C max" : string.Empty;
        return new TestLine(kind, $"{s.Minutes.ToString("0.#", Fr)} min · charge {s.Load} %{temp}", $"{s.Detail} · {s.Message} · {s.Date:dd/MM/yyyy HH:mm}", label) { StateKind = state };
    }

    private static (string State, string Verdict) Verdict(bool measured, StabilityResult? s)
    {
        if (s is null) return measured ? ("ok", "Performance mesurée · stabilité non testée") : ("muted", "Non testé");
        var line = Stab("", s);
        return (line.StateKind, line.StateKind switch { "ok" => "Aucune erreur détectée", "error" => line.State, _ => "Test incomplet ou arrêté" });
    }
}
