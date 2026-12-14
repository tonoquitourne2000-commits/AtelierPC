using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Input;
using AtelierPC.Core.Actions;
using AtelierPC.Core.Config;
using AtelierPC.Core.Diagnostics;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Info;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Core.State;

namespace AtelierPC.ViewModels;

/// <summary>Page générique : liste de cartes d'actions (Maintenance, Diagnostic, Personnalisation).</summary>
public sealed class ActionsPageViewModel : ObservableObject
{
    private readonly MainViewModel _main;

    public string Title { get; }
    public string Subtitle { get; }
    public AppPage Page { get; }
    public ObservableCollection<ActionCardViewModel> Cards { get; }

    public MainViewModel Main => _main;
    /// <summary>Page Personnalisation : affiche aussi l'atelier réseau (pare-feu, DNS, pause des mises à jour).</summary>
    public bool IsPersonalization => Page == AppPage.Personnalisation;

    public ActionsPageViewModel(MainViewModel main, AppPage page, string title, string subtitle)
    {
        _main = main;
        Page = page;
        Title = title;
        Subtitle = subtitle;
        Cards = new ObservableCollection<ActionCardViewModel>(main.CardsFor(page));
    }

    /// <summary>Avertissement propre à la page (ex. compte Windows différent pour la personnalisation).</summary>
    public string? Warning => Page == AppPage.Personnalisation && _main.RunsAsDifferentUser
        ? $"AtelierPC tourne sous le compte {_main.System?.CurrentUser}, alors que la session ouverte est celle de {_main.System?.ExplorerUser}. Les réglages « compte Windows en cours » (clic droit, barre des tâches) s'appliqueraient au mauvais compte : ouvrez AtelierPC depuis la session du client avec un compte administrateur."
        : Page == AppPage.Personnalisation && _main.System?.IsWindows11 == false
            ? "Ce poste est sous Windows 10 : le clic droit classique et l'alignement de la barre des tâches ne le concernent pas."
            : null;

    public bool HasWarning => Warning is not null;

    public async Task RefreshStatesAsync()
    {
        OnPropertyChanged(nameof(Warning));
        OnPropertyChanged(nameof(HasWarning));
        await Task.WhenAll(Cards.Select(c => c.RefreshStateAsync()));
    }
}

/// <summary>Carte d'information de l'accueil.</summary>
public sealed record InfoCard(string Title, string Value, string Detail, string Kind);

/// <summary>Action récente de l'historique.</summary>
public sealed record RecentItem(string Title, string Meta, string Kind);

public sealed class HomeViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private bool _isLoading = true;
    private string _subtitle = "Lecture de la fiche du poste…";

    public HomeViewModel(MainViewModel main)
    {
        _main = main;
        StandardCard = main.Card(ActionIds.StandardPreparation);
        RefreshCommand = new AsyncCommand(LoadAsync, () => !IsLoading);
    }

    public ActionCardViewModel StandardCard { get; }
    public ObservableCollection<InfoCard> Cards { get; } = new();

    private PcScoreResult? _score;
    public bool HasScore => _score is not null;
    public string ScoreValue => _score is null ? "—" : $"{_score.Total}/100";
    public string ScoreGrade => _score is null ? "Pas encore calculée" : _score.Grade;
    public string ScoreDetail => _score is null
        ? "Lancez le diagnostic complet pour noter ce PC."
        : $"{_score.Date:dd/MM/yyyy à HH:mm} · {(_score.Recommendations.Count == 0 ? "aucune recommandation" : $"{_score.Recommendations.Count} recommandation(s)")}";
    public string ScoreKind => _score is null ? "muted" : _score.Total >= 85 ? "ok" : _score.Total >= 70 ? "info" : _score.Total >= 50 ? "warn" : "error";
    public ICommand GoToScoreCommand => _goToScore ??= new RelayCommand(() => _main.CurrentPageKey = "note");
    private ICommand? _goToScore;

    public void RefreshScore()
    {
        _score = new ScoreStore(_main.Services.Paths).Load(_main.MachineName);
        foreach (var p in new[] { nameof(HasScore), nameof(ScoreValue), nameof(ScoreGrade), nameof(ScoreDetail), nameof(ScoreKind) }) OnPropertyChanged(p);
    }
    public ObservableCollection<string> Warnings { get; } = new();
    public ObservableCollection<RecentItem> Recent { get; } = new();
    public ICommand RefreshCommand { get; }

    public string StandardSoftware => string.Join(" · ", _main.Services.Settings.Software.Where(s => s.Default).Select(s => s.Name)
        .Concat(new[] { "Windows Update", "winget", "Defender" }));

    public bool IsLoading
    {
        get => _isLoading;
        private set => Set(ref _isLoading, value);
    }

    public string Subtitle
    {
        get => _subtitle;
        private set => Set(ref _subtitle, value);
    }

    public bool HasWarnings => Warnings.Count > 0;
    public bool HasRecent => Recent.Count > 0;

    public async Task LoadAsync()
    {
        IsLoading = true;
        Cards.Clear();
        SystemSnapshot? s = null;
        try
        {
            s = await _main.Services.Runner.ReadSystemAsync();
        }
        catch (Exception ex)
        {
            _main.Services.Logger.Write(LogLevel.Warn, "Fiche du poste", ex.Message);
        }
        _main.System = s;
        BuildCards(s);
        RebuildWarnings();
        RefreshRecent();
        RefreshScore();
        OnPropertyChanged(nameof(StandardSoftware));
        IsLoading = false;
    }

    private void BuildCards(SystemSnapshot? s)
    {
        if (s is null)
        {
            Subtitle = $"Poste {_main.MachineName} · fiche du poste indisponible";
            Cards.Add(new InfoCard("Fiche du poste", "Indisponible", "PowerShell n'a pas pu lire les informations du poste. Voir le journal.", "warn"));
            return;
        }

        var drive = AppDomain.CurrentDomain.BaseDirectory.Length >= 2 ? AppDomain.CurrentDomain.BaseDirectory[..2] : "";
        Subtitle = $"Poste {s.ComputerName ?? _main.MachineName} · {s.OsCaption?.Replace("Microsoft ", "")} {s.OsDisplayVersion} · lancé depuis {drive}";

        int? days = s.DaysSinceLastUpdate(DateTime.Today);
        string upd = days switch { null => "dernière mise à jour inconnue", 0 => "mis à jour aujourd'hui", 1 => "mis à jour hier", _ => $"dernière mise à jour il y a {days} jours" };
        string act = s.OsActivated switch { true => "Activé", false => "Non activé", null => "Activation inconnue" };
        Cards.Add(new InfoCard("Système", $"{s.OsCaption?.Replace("Microsoft ", "")} {s.OsDisplayVersion}".Trim(), $"{act} · {upd}",
            s.OsActivated == false || days > 45 ? "warn" : "muted"));

        Cards.Add(new InfoCard("Poste", $"{s.Manufacturer} {s.Model}".Trim() is { Length: > 0 } m ? m : "Inconnu",
            string.IsNullOrWhiteSpace(s.SerialNumber) ? "Numéro de série non renseigné" : $"N° de série : {s.SerialNumber}", "muted"));

        Cards.Add(new InfoCard("Processeur et mémoire", ShortCpu(s.CpuName),
            $"{s.CpuCores} cœurs, {s.CpuThreads} threads · {s.RamGb?.ToString("0.#", CultureInfo.GetCultureInfo("fr-FR"))} Go de mémoire",
            s.RamGb is < 7.5 ? "warn" : "muted"));

        var free = s.SystemDriveFreePercent;
        var health = s.SystemDiskHealth switch { "Healthy" => "bonne", null or "" => "inconnue", var h => h };
        Cards.Add(new InfoCard("Stockage", $"{s.SystemDiskModel ?? "Disque système"}{(string.IsNullOrWhiteSpace(s.SystemDiskMedia) || s.SystemDiskMedia == "Unspecified" ? "" : $" ({s.SystemDiskMedia})")}",
            $"Santé : {health} · {(free is null ? "espace libre inconnu" : $"{free} % libre")}",
            s.SystemDiskHealth is not (null or "Healthy") || free < 10 ? "warn" : "ok"));

        string bl = s.BitLockerProtection switch { 1 => $"BitLocker actif sur {Environment.GetEnvironmentVariable("SystemDrive")}", 0 => "BitLocker désactivé", _ => "BitLocker indisponible" };
        string def = s.DefenderRealtime switch { true => "Defender : protection en temps réel active", false => "Defender : protection en temps réel DÉSACTIVÉE", null => "Defender absent (autre antivirus ?)" };
        Cards.Add(new InfoCard("Sécurité", bl, def, s.DefenderRealtime == false ? "warn" : "ok"));

        Cards.Add(new InfoCard("Réseau", s.NetworkAdapter is null ? "Aucune connexion active" : $"{s.NetworkAdapter} · {s.IpAddress}",
            s.InternetReachable == true ? "Internet accessible" : "Pas d'accès à Internet",
            s.InternetReachable == true ? "ok" : "warn"));
    }

    private static string ShortCpu(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Processeur inconnu";
        return name.Replace("(R)", "").Replace("(TM)", "").Replace("(tm)", "").Replace(" CPU", "").Replace("  ", " ").Trim();
    }

    public void RebuildWarnings()
    {
        Warnings.Clear();
        var svc = _main.Services;
        if (!_main.IsAdmin) Warnings.Add("AtelierPC n'a pas les droits administrateur : relancez-le et acceptez l'invite Windows.");
        if (svc.Preferences.Simulation) Warnings.Add("Mode simulation actif : aucune action ne modifie réellement le poste (Paramètres).");
        foreach (var w in svc.StartupWarnings) Warnings.Add(w);
        if (_main.RunsAsDifferentUser)
            Warnings.Add($"AtelierPC tourne sous le compte {_main.System?.CurrentUser} et non sous celui de la session ouverte ({_main.System?.ExplorerUser}) : les réglages de personnalisation s'appliqueraient au mauvais compte.");
        if (new Core.Execution.SystemTools().FindWinget() is null)
            Warnings.Add("winget est absent : l'installation et la mise à jour des logiciels sont impossibles (voir Préparation › Installer winget).");
        if (_main.System?.DaysSinceLastUpdate(DateTime.Today) is > 45)
            Warnings.Add("Aucune mise à jour Windows installée depuis plus de 45 jours.");
        if (SmartService.FindSmartctl(svc.Paths) is null)
            Warnings.Add($"Outil SMART absent de la clé ({SmartService.RelativePath}) : la santé des disques sera seulement résumée par Windows.");
        if (File.Exists(Path.Combine(svc.Paths.StateDir, $"{FileLogSink.SafeName(_main.MachineName)}_windows_cible.json")))
            Warnings.Add("Une version cible de Windows est configurée sur ce PC : pensez à « Retirer la cible » (Préparation › Mettre à niveau Windows) une fois la mise à niveau terminée.");
        OnPropertyChanged(nameof(HasWarnings));
    }

    public void RefreshRecent()
    {
        Recent.Clear();
        foreach (var r in LogHistory.ReadRecent(_main.Services.Paths.LogsDir, _main.MachineName, 6))
        {
            var kind = r.Status switch { ActionStatus.Reussi => "ok", ActionStatus.ReussiAvecAvertissements => "warn", ActionStatus.Echec => "error", _ => "muted" };
            var day = r.Time.Date == DateTime.Today ? "Aujourd'hui" : r.Time.ToString("dd/MM");
            Recent.Add(new RecentItem(r.Action, $"{day} {r.Time:HH:mm} · {r.Technician} · {LogEntry.StatusLabel(r.Status)}", kind));
        }
        OnPropertyChanged(nameof(HasRecent));
    }
}

/// <summary>Logiciel du catalogue, cochable.</summary>
public sealed class PreparationViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private string? _wingetPath;

    public PreparationViewModel(MainViewModel main)
    {
        _main = main;
        InstallCard = main.Card(ActionIds.InstallSoftware);
        StandardCard = main.Card(ActionIds.StandardPreparation);
        Cards = new ObservableCollection<ActionCardViewModel>(main.CardsFor(AppPage.Preparation, ActionIds.InstallSoftware));
        Catalogue = new CatalogueViewModel(main);
        RefreshTools();
    }

    public ActionCardViewModel InstallCard { get; }
    public ActionCardViewModel StandardCard { get; }
    public ObservableCollection<ActionCardViewModel> Cards { get; }
    /// <summary>Catalogue d'installation (sélection, file, profils, préparation personnalisée).</summary>
    public CatalogueViewModel Catalogue { get; }

    public bool WingetFound => _wingetPath is not null;
    public string WingetStatus => _wingetPath is null
        ? "WinGet est absent : utilisez la carte « Installer winget » ci-dessous."
        : "WinGet est disponible sur ce poste.";

    /// <summary>Relit le catalogue après une modification des logiciels dans Paramètres.</summary>
    public void RebuildSoftware() => Catalogue.Reload();

    public void RefreshTools()
    {
        _wingetPath = new Core.Execution.SystemTools().FindWinget();
        OnPropertyChanged(nameof(WingetFound));
        OnPropertyChanged(nameof(WingetStatus));
    }

    public async Task RefreshStatesAsync()
    {
        RefreshTools();
        await Task.WhenAll(Cards.Select(c => c.RefreshStateAsync()));
    }
}

/// <summary>Ligne du tableau « avant / maintenant » du mode labo.</summary>
public sealed record StateRow(string Label, string Before, string Now, bool Changed);

/// <summary>Disque détecté, avec ses actions.</summary>
public sealed class DiskRow
{
    public DiskInfo Info { get; }
    public string Title => Info.Describe();
    public string Details { get; }
    public string Status { get; }
    /// <summary>« ok », « warn » ou « muted ».</summary>
    public string StatusKind { get; }
    public bool CanAct => !Info.IsProtectedSystemDisk;
    public int Number => Info.Number;
    /// <summary>Dernier état SMART connu (« Bon », « Prudence »…), null si jamais lu.</summary>
    public string? SmartHealth { get; init; }
    public string SmartKind { get; init; } = "info";
    public bool HasSmart => SmartHealth is not null;

    public DiskRow(DiskInfo info)
    {
        Info = info;
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(info.PartitionStyle) && info.PartitionStyle != "RAW") parts.Add(info.PartitionStyle!);
        if (info.PartitionStyle == "RAW") parts.Add("non initialisé (RAW) : ne pas initialiser !");
        parts.Add(string.IsNullOrWhiteSpace(info.Letters) ? "aucune lettre" : $"lettres {info.Letters}");
        if (!string.IsNullOrWhiteSpace(info.HealthStatus) && info.HealthStatus != "Healthy") parts.Add($"état {info.HealthStatus}");
        Details = info.IsProtectedSystemDisk ? "Disque de Windows : protégé, aucune action possible." : string.Join(" · ", parts);

        if (info.IsProtectedSystemDisk) { Status = "Système"; StatusKind = "muted"; }
        else if (info.IsOffline) { Status = info.IsReadOnly ? "Hors ligne · lecture seule" : "Hors ligne · protégé"; StatusKind = "warn"; }
        else if (info.IsReadOnly) { Status = "En ligne · lecture seule"; StatusKind = "ok"; }
        else { Status = "En ligne · écriture possible"; StatusKind = "warn"; }
    }
}

public sealed class RecoveryViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private bool _isLoading;
    private string? _snapshotInfo;

    public RecoveryViewModel(MainViewModel main)
    {
        _main = main;
        LabOnCard = main.Card(ActionIds.LabModeOn);
        LabOffCard = main.Card(ActionIds.LabModeOff);
        var readOnly = main.Card(ActionIds.DiskReadOnlyOnline);
        var offline = main.Card(ActionIds.DiskOffline);
        var write = main.Card(ActionIds.DiskClearReadOnly);
        ReadOnlyOnlineCommand = new AsyncCommand(p => _main.RunActionAsync(readOnly, false, p), p => !_main.IsBusy && p is int);
        OfflineCommand = new AsyncCommand(p => _main.RunActionAsync(offline, false, p), p => !_main.IsBusy && p is int);
        AllowWriteCommand = new AsyncCommand(p => _main.RunActionAsync(write, false, p), p => !_main.IsBusy && p is int);
        RefreshCommand = new AsyncCommand(RefreshAsync, () => !IsLoading);

        SmartCard = main.Card(DiskActions.SmartId);
        var quick = main.Card(DiskActions.QuickScanId);
        var full = main.Card(DiskActions.FullScanId);
        RescueCard = main.Card(DiskActions.RescueId);
        QuickScanCommand = new AsyncCommand(p => _main.RunActionAsync(quick, false, p), p => !_main.IsBusy && p is int);
        FullScanCommand = new AsyncCommand(p => _main.RunActionAsync(full, false, p), p => !_main.IsBusy && p is int);
        BrowseSourceCommand = new RelayCommand(() => SourceFolder = PickFolder("Dossier ou lecteur à sauver", SourceFolder) ?? SourceFolder);
        BrowseDestinationCommand = new RelayCommand(() => DestinationFolder = PickFolder("Destination de la copie (autre disque)", DestinationFolder) ?? DestinationFolder);
        RescueCommand = new AsyncCommand(() => _main.RunActionAsync(RescueCard, false, new ActionInputs { SourceFolder = SourceFolder, DestinationFolder = DestinationFolder }),
            () => !_main.IsBusy && !string.IsNullOrWhiteSpace(SourceFolder) && !string.IsNullOrWhiteSpace(DestinationFolder));
        QuickScanDescription = quick.Description;
    }

    public ActionCardViewModel SmartCard { get; }

    private System.Windows.Threading.DispatcherTimer? _watchTimer;
    private bool _watchSmart;

    /// <summary>Relevé SMART automatique toutes les 15 minutes tant que la page reste affichée.</summary>
    public bool WatchSmart
    {
        get => _watchSmart;
        set
        {
            if (!Set(ref _watchSmart, value)) return;
            if (value)
            {
                _watchTimer ??= new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(15) };
                _watchTimer.Tick -= OnWatchTick;
                _watchTimer.Tick += OnWatchTick;
                _watchTimer.Start();
            }
            else _watchTimer?.Stop();
        }
    }

    private void OnWatchTick(object? sender, EventArgs e)
    {
        if (SmartCard.RunCommand.CanExecute(null)) SmartCard.RunCommand.Execute(null);
    }
    public ActionCardViewModel RescueCard { get; }
    public ICommand QuickScanCommand { get; }
    public ICommand FullScanCommand { get; }
    public ICommand BrowseSourceCommand { get; }
    public ICommand BrowseDestinationCommand { get; }
    public ICommand RescueCommand { get; }
    public string QuickScanDescription { get; }
    public ObservableCollection<SmartDiskRow> SmartDisks { get; } = new();
    public bool HasSmartDisks => SmartDisks.Count > 0;

    private string? _sourceFolder;
    private string? _destinationFolder;
    public string? SourceFolder { get => _sourceFolder; set { if (Set(ref _sourceFolder, value)) CommandManager.InvalidateRequerySuggested(); } }
    public string? DestinationFolder { get => _destinationFolder; set { if (Set(ref _destinationFolder, value)) CommandManager.InvalidateRequerySuggested(); } }

    private static string? PickFolder(string title, string? current)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = title, Multiselect = false };
        if (!string.IsNullOrWhiteSpace(current) && Directory.Exists(current)) dlg.InitialDirectory = current;
        return dlg.ShowDialog() == true ? dlg.FolderName : null;
    }

    public void SetSmart(IReadOnlyList<DiskHealthEntry> entries)
    {
        SmartDisks.Clear();
        foreach (var e in entries) SmartDisks.Add(new SmartDiskRow(e));
        OnPropertyChanged(nameof(HasSmartDisks));
    }

    public ActionCardViewModel LabOnCard { get; }
    public ActionCardViewModel LabOffCard { get; }
    public ObservableCollection<StateRow> Rows { get; } = new();
    public ObservableCollection<DiskRow> Disks { get; } = new();
    public ICommand ReadOnlyOnlineCommand { get; }
    public ICommand OfflineCommand { get; }
    public ICommand AllowWriteCommand { get; }
    public ICommand RefreshCommand { get; }

    public bool IsLoading { get => _isLoading; private set => Set(ref _isLoading, value); }
    public bool LabActive => _main.LabActive;
    public string? SnapshotInfo { get => _snapshotInfo; private set => Set(ref _snapshotInfo, value); }
    public bool HasDisks => Disks.Count > 0;

    public async Task RefreshAsync()
    {
        if (IsLoading) return;
        IsLoading = true;
        try
        {
            _main.RefreshLabState();
            OnPropertyChanged(nameof(LabActive));
            var ctx = _main.Services.Runner.CreateReadContext("Récupération");
            var now = await Task.Run(() => RecoveryActions.ReadCurrentState(ctx));
            var before = _main.Services.States.LoadLab(_main.MachineName);
            SnapshotInfo = before is null
                ? "Aucun état d'origine sauvegardé : le mode labo n'est pas actif sur ce poste."
                : $"État d'origine sauvegardé le {before.CreatedAt:dd/MM/yyyy à HH:mm} par {before.Technician}.";

            Rows.Clear();
            void Row(string label, string? b, string n) => Rows.Add(new StateRow(label, b ?? "—", n, b is not null && b != n));
            Row("Montage automatique", before is null ? null : OnOff(WindowsOps.AutomountEnabled(before)), OnOff(WindowsOps.AutomountEnabled(now)));
            Row("Politique SAN (nouveaux disques)", before is null ? null : SanPolicyNames.Describe(before.SanPolicy), SanPolicyNames.Describe(now.SanPolicy));
            Row("TRIM NTFS", before is null ? null : Trim(before.TrimNtfsDisabled), Trim(now.TrimNtfsDisabled));
            if (now.TrimRefsDisabled is not null || before?.TrimRefsDisabled is not null)
                Row("TRIM ReFS", before is null ? null : Trim(before.TrimRefsDisabled), Trim(now.TrimRefsDisabled));
            Row("Veille sur secteur", before is null ? null : WindowsOps.DescribeSeconds(before.StandbyAcSeconds), WindowsOps.DescribeSeconds(now.StandbyAcSeconds));
            Row("Arrêt des disques sur secteur", before is null ? null : WindowsOps.DescribeSeconds(before.DiskAcSeconds), WindowsOps.DescribeSeconds(now.DiskAcSeconds));

            var disks = await Task.Run(() => RecoveryActions.ReadDisks(ctx));
            var smart = DiskActions.LoadSummary(_main.Services.Paths, _main.MachineName);
            Disks.Clear();
            foreach (var d in disks)
            {
                var line = smart?.Disks.FirstOrDefault(x => x.Number == d.Number);
                Disks.Add(new DiskRow(d)
                {
                    SmartHealth = line is null ? null : $"SMART : {SmartEvaluator.Label(line.Health)}",
                    SmartKind = line?.Health switch { DiskHealth.Bon => "ok", DiskHealth.Prudence => "warn", DiskHealth.Mauvais => "error", _ => "info" },
                });
            }
            OnPropertyChanged(nameof(HasDisks));
        }
        catch (Exception ex)
        {
            SnapshotInfo = $"Lecture de l'état impossible : {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private static string OnOff(bool on) => on ? "Activé" : "Désactivé";
    private static string Trim(bool? disabled) => disabled switch { true => "Désactivé", false => "Activé", null => "Inconnu" };
}

/// <summary>Fichier journal listé dans la page Journaux.</summary>
public sealed record LogFileRow(string Path, string Title, string Meta);

public sealed class LogsViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private LogFileRow? _selected;
    private string _content = string.Empty;

    public LogsViewModel(MainViewModel main)
    {
        _main = main;
        RefreshCommand = new RelayCommand(Refresh);
        OpenLogsCommand = new RelayCommand(() => MainViewModel.OpenInExplorer(_main.Services.Paths.LogsDir));
        OpenReportsCommand = new RelayCommand(() => MainViewModel.OpenInExplorer(_main.Services.Paths.ReportsDir));
    }

    public ObservableCollection<LogFileRow> Files { get; } = new();
    public ICommand RefreshCommand { get; }
    public ICommand OpenLogsCommand { get; }
    public ICommand OpenReportsCommand { get; }
    public string Location => _main.Services.Paths.LogsDir;

    public LogFileRow? Selected
    {
        get => _selected;
        set
        {
            if (!Set(ref _selected, value)) return;
            LoadContent();
        }
    }

    public string Content { get => _content; private set => Set(ref _content, value); }

    public void Refresh()
    {
        var keep = _selected?.Path;
        Files.Clear();
        foreach (var f in LogHistory.ListFiles(_main.Services.Paths.LogsDir))
        {
            var size = f.Size >= 1024 * 1024 ? $"{f.Size / (1024.0 * 1024):0.0} Mo" : $"{Math.Max(1, f.Size / 1024)} Ko";
            Files.Add(new LogFileRow(f.Path, f.Machine, $"{f.Day:dddd d MMMM yyyy} · {size}"));
        }
        Selected = Files.FirstOrDefault(f => f.Path == keep) ?? Files.FirstOrDefault();
        LoadContent();
    }

    private void LoadContent()
    {
        if (_selected is null) { Content = "Aucun journal pour l'instant."; return; }
        var lines = LogHistory.ReadLinesShared(_selected.Path);
        // Les plus récentes en dernier ; on limite l'affichage aux 3000 dernières lignes.
        Content = string.Join(Environment.NewLine, lines.Skip(Math.Max(0, lines.Count - 3000)));
    }
}

/// <summary>Ligne éditable du catalogue de logiciels.</summary>
public sealed class SoftwareRow : ObservableObject
{
    private string _name;
    private string _wingetId;
    private bool _default;
    public string Name { get => _name; set => Set(ref _name, value); }
    public string WingetId { get => _wingetId; set => Set(ref _wingetId, value); }
    public bool Default { get => _default; set => Set(ref _default, value); }
    public SoftwareRow(string name, string id, bool isDefault) { _name = name; _wingetId = id; _default = isDefault; }
}

public sealed class SettingsViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private string? _saveMessage;
    private string _saveKind = "ok";

    public SettingsViewModel(MainViewModel main)
    {
        _main = main;
        AddSoftwareCommand = new RelayCommand(() => Software.Add(new SoftwareRow("Nouveau logiciel", "Editeur.Logiciel", false)));
        RemoveSoftwareCommand = new RelayCommand(p => { if (p is SoftwareRow r) Software.Remove(r); });
        SaveSoftwareCommand = new RelayCommand(SaveSoftware, () => !_main.IsBusy);
        ResetSoftwareCommand = new RelayCommand(LoadSoftware);
        OpenConfigCommand = new RelayCommand(() => MainViewModel.OpenInExplorer(_main.Services.Paths.ConfigDir));
        RemoveTechnicianCommand = new RelayCommand(RemoveTechnician);
        LoadSoftware();
        RefreshTechnicians();
    }

    public ObservableCollection<SoftwareRow> Software { get; } = new();
    public ObservableCollection<string> Technicians { get; } = new();
    public ICommand AddSoftwareCommand { get; }
    public ICommand RemoveSoftwareCommand { get; }
    public ICommand SaveSoftwareCommand { get; }
    public ICommand ResetSoftwareCommand { get; }
    public ICommand OpenConfigCommand { get; }
    public ICommand RemoveTechnicianCommand { get; }

    public bool IsDark
    {
        get => _main.Services.Preferences.Theme == ThemeChoice.Sombre;
        set { if (value) SetTheme(ThemeChoice.Sombre); }
    }

    public bool IsLight
    {
        get => _main.Services.Preferences.Theme == ThemeChoice.Clair;
        set { if (value) SetTheme(ThemeChoice.Clair); }
    }

    public bool Simulation
    {
        get => _main.Services.Preferences.Simulation;
        set
        {
            if (_main.Services.Preferences.Simulation == value) return;
            _main.Services.Preferences.Simulation = value;
            _main.Services.SavePreferences();
            _main.Services.Logger.Write(LogLevel.Warn, "AtelierPC", value ? "Mode simulation activé." : "Mode simulation désactivé.");
            OnPropertyChanged();
            _main.NotifySimulationChanged();
        }
    }

    public string? SaveMessage { get => _saveMessage; private set { if (Set(ref _saveMessage, value)) OnPropertyChanged(nameof(HasSaveMessage)); } }
    public bool HasSaveMessage => !string.IsNullOrEmpty(_saveMessage);
    public string SaveKind { get => _saveKind; private set => Set(ref _saveKind, value); }

    /// <summary>Version de Windows 11 visée par « Mettre à niveau Windows » (ex. 26H2).</summary>
    public string TargetVersion
    {
        get => _targetVersion ??= _main.Services.Settings.Windows.TargetVersion;
        set => Set(ref _targetVersion, value?.Trim().ToUpperInvariant());
    }
    private string? _targetVersion;
    private string? _targetMessage;
    public string? TargetMessage { get => _targetMessage; private set { if (Set(ref _targetMessage, value)) OnPropertyChanged(nameof(HasTargetMessage)); } }
    public bool HasTargetMessage => !string.IsNullOrEmpty(_targetMessage);
    public ICommand SaveTargetCommand => _saveTarget ??= new RelayCommand(SaveTarget, () => !_main.IsBusy);
    private ICommand? _saveTarget;

    private void SaveTarget()
    {
        var v = TargetVersion;
        if (!AppSettings.IsWindowsVersion(v))
        {
            TargetMessage = "Format attendu : deux chiffres, « H », puis 1 ou 2 (ex. 26H2).";
            return;
        }
        var current = _main.Services.Settings;
        var updated = new AppSettings
        {
            Version = current.Version,
            Brand = current.Brand,
            Office = current.Office,
            Software = current.Software,
            Windows = new WindowsSettings { TargetVersion = v },
        };
        try
        {
            _main.Services.SaveSettings(updated);
            TargetMessage = $"Version visée enregistrée : Windows 11 {v}.";
            _main.Services.Logger.Write(LogLevel.Info, "Paramètres", $"Version de Windows visée : {v}.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TargetMessage = $"Enregistrement impossible : {ex.Message}";
        }
    }

    // --- Atelier (en-tête des rapports) ---------------------------------------------------

    private string? _brandCompany, _brandTagline, _brandContact, _brandMessage;
    public string BrandCompany { get => _brandCompany ??= _main.Services.Settings.Brand.Company; set => Set(ref _brandCompany, value); }
    public string BrandTagline { get => _brandTagline ??= _main.Services.Settings.Brand.Tagline; set => Set(ref _brandTagline, value); }
    public string BrandContact { get => _brandContact ??= _main.Services.Settings.Brand.Contact; set => Set(ref _brandContact, value); }
    public string? BrandMessage { get => _brandMessage; private set => Set(ref _brandMessage, value); }
    public ICommand SaveBrandCommand => _saveBrand ??= new RelayCommand(SaveBrand, () => !_main.IsBusy);
    private ICommand? _saveBrand;

    private void SaveBrand()
    {
        var current = _main.Services.Settings;
        var updated = new AppSettings
        {
            Version = current.Version,
            Brand = new BrandSettings { AppName = current.Brand.AppName, Company = BrandCompany.Trim(), Tagline = BrandTagline.Trim(), Contact = BrandContact.Trim() },
            Office = current.Office,
            Software = current.Software,
            Windows = current.Windows,
        };
        try
        {
            var problems = _main.Services.SaveSettings(updated);
            BrandMessage = problems.Count == 0 ? "Enregistré sur la clé." : string.Join(" ", problems);
            _main.Services.Logger.Write(LogLevel.Info, "Paramètres", "En-tête des rapports modifié.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            BrandMessage = $"Enregistrement impossible : {ex.Message}";
        }
    }

    public IEnumerable<string> OfficeProducts => _main.Services.Settings.Office.Products.Select(p => $"{p.Label}  ({p.ProductId}, canal {p.Channel})");
    public string KeyFolder => _main.Services.Paths.Root;
    public string DataFolder => _main.Services.Paths.DataRoot;
    public string OdtStatus => File.Exists(_main.Services.Paths.Resolve(_main.Services.Settings.Office.SetupPath))
        ? "Office Deployment Tool présent"
        : $"Office Deployment Tool absent ({_main.Services.Settings.Office.SetupPath})";
    public string Version => _main.AppVersion;

    private void SetTheme(ThemeChoice theme)
    {
        _main.Services.Preferences.Theme = theme;
        _main.Services.SavePreferences();
        Services.ThemeService.Apply(theme);
        OnPropertyChanged(nameof(IsDark));
        OnPropertyChanged(nameof(IsLight));
    }

    public void RefreshTechnicians()
    {
        Technicians.Clear();
        foreach (var t in _main.Services.Preferences.Technicians) Technicians.Add(t);
    }

    private void RemoveTechnician(object? p)
    {
        if (p is not string name || string.Equals(name, _main.Technician, StringComparison.OrdinalIgnoreCase)) return;
        _main.Services.Preferences.Technicians.RemoveAll(t => string.Equals(t, name, StringComparison.OrdinalIgnoreCase));
        _main.Services.SavePreferences();
        RefreshTechnicians();
    }

    private void LoadSoftware()
    {
        Software.Clear();
        foreach (var s in _main.Services.Settings.Software) Software.Add(new SoftwareRow(s.Name, s.WingetId, s.Default));
        SaveMessage = null;
    }

    private void SaveSoftware()
    {
        var invalid = Software.Where(r => string.IsNullOrWhiteSpace(r.Name) || !AppSettings.IsValidWingetId(r.WingetId?.Trim())).Select(r => r.Name).ToList();
        if (invalid.Count > 0)
        {
            SaveKind = "error";
            SaveMessage = $"Non enregistré : identifiant winget invalide pour {string.Join(", ", invalid)} (lettres, chiffres, points et tirets uniquement).";
            return;
        }
        var current = _main.Services.Settings;
        var updated = new AppSettings
        {
            Version = current.Version,
            Brand = current.Brand,
            Office = current.Office,
            Windows = current.Windows,
            Software = Software.Select(r => new SoftwareItem { Name = r.Name.Trim(), WingetId = r.WingetId.Trim(), Default = r.Default }).ToList(),
        };
        try
        {
            var problems = _main.Services.SaveSettings(updated);
            SaveKind = problems.Count == 0 ? "ok" : "warn";
            SaveMessage = problems.Count == 0 ? "Catalogue enregistré sur la clé." : string.Join(" ", problems);
            _main.Services.Logger.Write(LogLevel.Info, "Paramètres", $"Catalogue de logiciels modifié ({updated.Software.Count} logiciels).");
            _main.Preparation.RebuildSoftware();
            LoadSoftwareKeepMessage();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SaveKind = "error";
            SaveMessage = $"Enregistrement impossible : {ex.Message}";
        }
    }

    private void LoadSoftwareKeepMessage()
    {
        var msg = SaveMessage;
        LoadSoftware();
        SaveMessage = msg;
    }
}
