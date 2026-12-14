using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using AtelierPC.Core.Actions;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Config;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Core.Reports;
using AtelierPC.Dialogs;
using AtelierPC.Services;
using Microsoft.Win32;

namespace AtelierPC.ViewModels;

/// <summary>État d'une ligne du catalogue pendant une file d'installation.</summary>
public enum PackageState { Aucun, EnAttente, EnCours, Reussi, AVerifier, Echec, Annule, Simulation }

/// <summary>Logiciel du catalogue, avec sa case à cocher et son état d'installation.</summary>
public sealed class CatalogueItem : ObservableObject
{
    private static readonly Color[] Palette =
    [
        Color.FromRgb(0x25, 0x63, 0xEB), Color.FromRgb(0x0E, 0x9F, 0x6E), Color.FromRgb(0xD9, 0x77, 0x06),
        Color.FromRgb(0x7C, 0x3A, 0xED), Color.FromRgb(0xDB, 0x27, 0x77), Color.FromRgb(0x08, 0x91, 0xB2),
        Color.FromRgb(0x65, 0xA3, 0x0D), Color.FromRgb(0xDC, 0x26, 0x26), Color.FromRgb(0x47, 0x55, 0x69),
        Color.FromRgb(0x92, 0x40, 0x0E), Color.FromRgb(0x4F, 0x46, 0xE5),
    ];

    private bool _isSelected;
    private PackageState _state;
    private string _stateText = string.Empty;
    private string _installed = string.Empty;

    public CatalogueItem(CatalogEntry entry, Action onSelectionChanged)
    {
        Entry = entry;
        _onSelectionChanged = onSelectionChanged;
        var brush = new SolidColorBrush(Palette[Math.Abs(StableHash(entry.Category)) % Palette.Length]);
        brush.Freeze();
        Accent = brush;
    }

    private readonly Action _onSelectionChanged;

    public CatalogEntry Entry { get; }
    public string Name => Entry.Name;
    public string Description => Entry.Description;
    public string Category => Entry.Category;
    public string WingetId => Entry.WingetId;
    public string Monogram => Entry.Monogram;
    public Brush Accent { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set { if (Set(ref _isSelected, value)) _onSelectionChanged(); }
    }

    public PackageState State
    {
        get => _state;
        set
        {
            if (!Set(ref _state, value)) return;
            OnPropertyChanged(nameof(StateKind));
            OnPropertyChanged(nameof(IsRunning));
            if (string.IsNullOrEmpty(_stateText) || value is PackageState.EnAttente or PackageState.EnCours) StateText = Label(value);
        }
    }

    /// <summary>Texte de l'état (libellé, ou message de WinGet traduit).</summary>
    public string StateText { get => _stateText; set { if (Set(ref _stateText, value)) OnPropertyChanged(nameof(HasState)); } }
    public bool HasState => !string.IsNullOrEmpty(_stateText);
    public bool IsRunning => _state == PackageState.EnCours;

    /// <summary>« ok », « warn », « error », « run » ou « muted » pour la pastille d'état.</summary>
    public string StateKind => _state switch
    {
        PackageState.Reussi => "ok",
        PackageState.AVerifier => "warn",
        PackageState.Echec => "error",
        PackageState.EnCours => "run",
        _ => "muted",
    };

    /// <summary>Version installée détectée par l'inventaire WinGet (vide si non vérifiée).</summary>
    public string Installed { get => _installed; set { if (Set(ref _installed, value)) OnPropertyChanged(nameof(HasInstalled)); } }
    public bool HasInstalled => !string.IsNullOrEmpty(_installed);

    /// <summary>Dernière opération en échec, pour « Réessayer les échecs ».</summary>
    public string? FailedVerb { get; set; }

    public void ResetState() { _stateText = string.Empty; State = PackageState.Aucun; OnPropertyChanged(nameof(StateText)); OnPropertyChanged(nameof(HasState)); }

    public static string Label(PackageState s) => s switch
    {
        PackageState.EnAttente => "En attente",
        PackageState.EnCours => "En cours…",
        PackageState.Reussi => "Réussi",
        PackageState.AVerifier => "À vérifier",
        PackageState.Echec => "Échec",
        PackageState.Annule => "Non lancé",
        PackageState.Simulation => "Simulation",
        _ => string.Empty,
    };

    private static int StableHash(string s)
    {
        unchecked
        {
            int h = 17;
            foreach (var c in s) h = h * 31 + c;
            return h & 0x7FFFFFFF;
        }
    }
}

/// <summary>Profils de sélection (ensembles d'identifiants WinGet), enregistrés sur la clé.</summary>
public sealed class ProfileStore
{
    public string Default { get; set; } = "Standard FH";

    public Dictionary<string, string[]> Profiles { get; set; } = new()
    {
        ["Standard FH"] = ["Mozilla.Firefox.fr", "VideoLAN.VLC", "7zip.7zip", "Adobe.Acrobat.Reader.64-bit"],
        ["PC Gamer"] = ["Valve.Steam", "EpicGames.EpicGamesLauncher", "Discord.Discord", "GOG.Galaxy", "ElectronicArts.EADesktop", "Ubisoft.Connect", "Mozilla.Firefox.fr", "VideoLAN.VLC"],
        ["Bureautique"] = ["Mozilla.Firefox.fr", "TheDocumentFoundation.LibreOffice", "Mozilla.Thunderbird.fr", "Adobe.Acrobat.Reader.64-bit", "7zip.7zip"],
        ["Diagnostic atelier"] = ["CrystalDewWorld.CrystalDiskInfo", "CrystalDewWorld.CrystalDiskMark", "CPUID.CPU-Z", "TechPowerUp.GPU-Z", "REALiX.HWiNFO"],
    };
}

/// <summary>Étape de la préparation personnalisée (ordre modifiable).</summary>
public sealed class PlanStep(string id, string label, bool active) : ObservableObject
{
    private bool _active = active;
    public string Id { get; } = id;
    public string Label { get; } = label;
    public bool Active { get => _active; set => Set(ref _active, value); }
}

/// <summary>
/// Catalogue d'installation façon Ninite : cases à cocher, résumé de la sélection,
/// installation de la seule sélection avec un état par logiciel, profils et préparation personnalisée.
/// </summary>
public sealed class CatalogueViewModel : ObservableObject
{
    public const string ReportStep = "rapport";
    private const string AllCategories = "Toutes les catégories";

    private readonly MainViewModel _main;
    private readonly List<CatalogueItem> _all = new();
    private ProfileStore _store = new();
    private string _profileName = string.Empty;
    private string _query = string.Empty;
    private string _category = AllCategories;
    private bool _onlySelected;
    private bool _queueRunning;
    private bool _stopRequested;
    private string _queueText = string.Empty;
    private double _queuePercent;
    private string _message = string.Empty;

    public CatalogueViewModel(MainViewModel main)
    {
        _main = main;
        View = CollectionViewSource.GetDefaultView(Items);
        View.Filter = o => o is CatalogueItem x && Matches(x);
        View.GroupDescriptions.Add(new PropertyGroupDescription(nameof(CatalogueItem.Category)));

        SelectVisibleCommand = new RelayCommand(() => { foreach (var x in View.Cast<CatalogueItem>()) x.IsSelected = true; }, () => !_queueRunning);
        ClearSelectionCommand = new RelayCommand(() => { foreach (var x in _all) x.IsSelected = false; }, () => !_queueRunning);
        UnselectCommand = new RelayCommand(p => { if (p is CatalogueItem x) x.IsSelected = false; }, _ => !_queueRunning);
        InstallSelectedCommand = new AsyncCommand(() => RunQueueAsync(Verb.Installer, Selected.ToArray()), CanStart);
        UpdateSelectedCommand = new AsyncCommand(() => RunQueueAsync(Verb.MettreAJour, Selected.ToArray()), CanStart);
        RetryFailedCommand = new AsyncCommand(() => RunQueueAsync(Verb.Installer, _all.Where(x => x.State == PackageState.Echec && x.FailedVerb == Verb.Installer).ToArray()),
            () => CanStart() && _all.Any(x => x.State == PackageState.Echec && x.FailedVerb == Verb.Installer));
        InstallOneCommand = new AsyncCommand(p => p is CatalogueItem x ? RunQueueAsync(Verb.Installer, [x]) : Task.CompletedTask, _ => CanStart());
        UpdateOneCommand = new AsyncCommand(p => p is CatalogueItem x ? RunQueueAsync(Verb.MettreAJour, [x]) : Task.CompletedTask, _ => CanStart());
        RemoveOneCommand = new AsyncCommand(p => p is CatalogueItem x ? RunQueueAsync(Verb.Desinstaller, [x]) : Task.CompletedTask, _ => CanStart());
        StopCommand = new RelayCommand(() => { _stopRequested = true; Message = "Arrêt demandé : la file s'arrêtera après le logiciel en cours."; }, () => _queueRunning && !_stopRequested);
        InventoryCommand = new AsyncCommand(InventoryAsync, CanStart);

        LoadProfileCommand = new RelayCommand(() => Guard(() => ApplyProfile(RequireProfile())), () => !_queueRunning);
        SaveProfileCommand = new RelayCommand(() => Guard(SaveProfile), () => !_queueRunning);
        DeleteProfileCommand = new RelayCommand(() => Guard(DeleteProfile), () => !_queueRunning);
        DefaultProfileCommand = new RelayCommand(() => Guard(SetDefaultProfile), () => !_queueRunning);
        ImportProfileCommand = new RelayCommand(() => Guard(ImportProfile), () => !_queueRunning);
        ExportProfileCommand = new RelayCommand(() => Guard(ExportProfile));

        MoveUpCommand = new RelayCommand(p => Move(p as PlanStep, -1), _ => !_queueRunning);
        MoveDownCommand = new RelayCommand(p => Move(p as PlanStep, +1), _ => !_queueRunning);
        RunPlanCommand = new AsyncCommand(RunPlanAsync, CanStart);

        Plan = new ObservableCollection<PlanStep>
        {
            new(ActionIds.InstallSoftware, "Installer la sélection du catalogue", true),
            new(ActionIds.WindowsUpdate, "Windows Update et pilotes proposés", true),
            new(ActionIds.WingetUpgrade, "Mettre à jour les logiciels déjà installés", false),
            new(ActionIds.DefenderUpdate, "Actualiser Microsoft Defender", true),
            new(ComfortTweaks.ThisPcId, "Icône « Ce PC » sur le bureau", true),
            new(ActionIds.TaskbarLeft, "Barre des tâches alignée à gauche (Windows 11)", false),
            new(ActionIds.ClassicContextMenu, "Menu clic droit classique (Windows 11)", false),
            new(ActionIds.PhotoViewer, "Visionneuse de photos Windows", false),
            new(BenchActions.CpuId, "Mesure de performance du processeur", false),
            new(BenchActions.RamId, "Mesure du débit mémoire", false),
            new(DiskActions.SmartId, "Santé SMART des disques", true),
            new(GpuBenchmark.BenchId, "Mesure de performance de la carte graphique", false),
            new(ReportStep, "Rapport complet HTML et PDF", true),
        };

        Reload();
    }

    private static class Verb
    {
        public const string Installer = "installer";
        public const string MettreAJour = "mettre à jour";
        public const string Desinstaller = "désinstaller";
    }

    public ObservableCollection<CatalogueItem> Items { get; } = new();
    public ICollectionView View { get; }
    public ObservableCollection<CatalogueItem> Selected { get; } = new();
    public ObservableCollection<string> Categories { get; } = new();
    public ObservableCollection<string> ProfileNames { get; } = new();
    public ObservableCollection<PlanStep> Plan { get; }

    public ICommand SelectVisibleCommand { get; }
    public ICommand ClearSelectionCommand { get; }
    public ICommand UnselectCommand { get; }
    public ICommand InstallSelectedCommand { get; }
    public ICommand UpdateSelectedCommand { get; }
    public ICommand RetryFailedCommand { get; }
    public ICommand InstallOneCommand { get; }
    public ICommand UpdateOneCommand { get; }
    public ICommand RemoveOneCommand { get; }
    public ICommand StopCommand { get; }
    public ICommand InventoryCommand { get; }
    public ICommand LoadProfileCommand { get; }
    public ICommand SaveProfileCommand { get; }
    public ICommand DeleteProfileCommand { get; }
    public ICommand DefaultProfileCommand { get; }
    public ICommand ImportProfileCommand { get; }
    public ICommand ExportProfileCommand { get; }
    public ICommand MoveUpCommand { get; }
    public ICommand MoveDownCommand { get; }
    public ICommand RunPlanCommand { get; }

    public string Query { get => _query; set { if (Set(ref _query, value)) View.Refresh(); } }
    public string Category { get => _category; set { if (Set(ref _category, value ?? AllCategories)) View.Refresh(); } }
    public bool OnlySelected { get => _onlySelected; set { if (Set(ref _onlySelected, value)) View.Refresh(); } }
    public string ProfileName { get => _profileName; set => Set(ref _profileName, value ?? string.Empty); }
    public string DefaultProfile => _store.Default;

    public bool QueueRunning { get => _queueRunning; private set { if (Set(ref _queueRunning, value)) CommandManager.InvalidateRequerySuggested(); } }
    public string QueueText { get => _queueText; private set => Set(ref _queueText, value); }
    public double QueuePercent { get => _queuePercent; private set => Set(ref _queuePercent, value); }
    public string Message { get => _message; set { if (Set(ref _message, value)) OnPropertyChanged(nameof(HasMessage)); } }
    public bool HasMessage => !string.IsNullOrEmpty(_message);

    public int SelectedCount => Selected.Count;
    public bool HasSelection => Selected.Count > 0;
    public string SelectionTitle => Selected.Count switch
    {
        0 => "Aucun logiciel sélectionné",
        1 => "1 logiciel sélectionné",
        var n => $"{n} logiciels sélectionnés",
    };
    public string CountText => $"{_all.Count} logiciels au catalogue · {Categories.Count - 1} catégories";

    private string ProfilesPath => Path.Combine(_main.Services.Paths.DataRoot, "profils-fh.json");

    private bool CanStart() => !_queueRunning && !_main.IsBusy;

    // --- Chargement -------------------------------------------------------------------

    /// <summary>Relit le catalogue (après une modification des logiciels dans Paramètres, par exemple).</summary>
    public void Reload()
    {
        var previous = _all.Where(x => x.IsSelected).Select(x => x.WingetId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var entries = SoftwareCatalog.Load(_main.Services.Paths.ConfigDir, _main.Services.Settings.Software, out var warning);
        _all.Clear();
        Items.Clear();
        foreach (var e in entries)
        {
            var item = new CatalogueItem(e, SelectionChanged);
            _all.Add(item);
            Items.Add(item);
        }

        Categories.Clear();
        Categories.Add(AllCategories);
        foreach (var c in _all.Select(x => x.Category).Distinct(StringComparer.OrdinalIgnoreCase)) Categories.Add(c);
        if (!Categories.Contains(_category)) Category = AllCategories;

        LoadProfiles(out var profileWarning);
        if (previous.Count > 0) foreach (var x in _all) x.IsSelected = previous.Contains(x.WingetId);
        else if (_store.Profiles.TryGetValue(_store.Default, out var ids)) ApplyIds(ids, quiet: true);

        Message = warning ?? profileWarning ?? string.Empty;
        OnPropertyChanged(nameof(CountText));
        SelectionChanged();
    }

    private void LoadProfiles(out string? warning)
    {
        warning = null;
        try
        {
            if (File.Exists(ProfilesPath))
                _store = JsonSerializer.Deserialize<ProfileStore>(File.ReadAllText(ProfilesPath)) ?? new ProfileStore();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            warning = $"Profils illisibles ({ex.Message}) : profils par défaut utilisés.";
            _store = new ProfileStore();
        }
        if (_store.Profiles.Count == 0) _store = new ProfileStore();
        if (!_store.Profiles.ContainsKey(_store.Default)) _store.Default = _store.Profiles.Keys.First();
        RefreshProfileNames(_store.Default);
    }

    private void RefreshProfileNames(string current)
    {
        ProfileNames.Clear();
        foreach (var n in _store.Profiles.Keys.OrderBy(k => k, StringComparer.CurrentCultureIgnoreCase)) ProfileNames.Add(n);
        ProfileName = current;
        OnPropertyChanged(nameof(DefaultProfile));
    }

    private bool Matches(CatalogueItem x) =>
        (_category == AllCategories || x.Category.Equals(_category, StringComparison.OrdinalIgnoreCase))
        && (!_onlySelected || x.IsSelected)
        && (string.IsNullOrWhiteSpace(_query)
            || x.Name.Contains(_query.Trim(), StringComparison.CurrentCultureIgnoreCase)
            || x.Description.Contains(_query.Trim(), StringComparison.CurrentCultureIgnoreCase)
            || x.WingetId.Contains(_query.Trim(), StringComparison.OrdinalIgnoreCase));

    private void SelectionChanged()
    {
        var now = _all.Where(x => x.IsSelected).ToList();
        if (!now.SequenceEqual(Selected))
        {
            Selected.Clear();
            foreach (var x in now) Selected.Add(x);
        }
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectionTitle));
        if (_onlySelected) View.Refresh();
    }

    // --- File d'installation ----------------------------------------------------------

    private async Task RunQueueAsync(string verb, CatalogueItem[] queue)
    {
        if (queue.Length == 0)
        {
            DialogService.Inform("Catalogue", verb == Verb.Installer ? "Cochez au moins un logiciel à installer." : "Cochez au moins un logiciel.");
            return;
        }
        var title = verb switch { Verb.Desinstaller => "Désinstaller", Verb.MettreAJour => "Mettre à jour", _ => "Installer" };
        var list = string.Join("\n", queue.Select(x => $"• {x.Name}"));
        var kind = verb == Verb.Desinstaller ? DialogKind.Danger : DialogKind.Warning;
        var extra = verb == Verb.Desinstaller ? "\n\nLes données de l'utilisateur ne sont pas effacées par WinGet, mais le logiciel ne sera plus utilisable." : "\n\nSource : dépôt officiel WinGet (Microsoft), installation silencieuse.";
        if (_main.IsSimulation) extra += "\n\nMode simulation actif : rien ne sera installé.";
        if (!DialogService.Confirm($"{title} {(queue.Length == 1 ? queue[0].Name : $"{queue.Length} logiciels")}", list + extra, title, kind)) return;

        var card = verb switch
        {
            Verb.MettreAJour => _main.Card("catalogue-update"),
            Verb.Desinstaller => _main.Card("catalogue-remove"),
            _ => _main.Card(ActionIds.InstallSoftware),
        };

        QueueRunning = true;
        _stopRequested = false;
        foreach (var x in queue) { x.ResetState(); x.State = PackageState.EnAttente; }
        int done = 0, ok = 0, failed = 0;
        try
        {
            foreach (var x in queue)
            {
                if (_stopRequested) { x.StateText = "Non lancé (arrêt demandé)"; x.State = PackageState.Annule; continue; }
                QueueText = $"{done + 1}/{queue.Length} · {x.Name}";
                QueuePercent = 100.0 * done / queue.Length;
                x.State = PackageState.EnCours;

                object parameter = verb == Verb.Installer
                    ? new List<SoftwareItem> { x.Entry.ToItem() }
                    : new ActionInputs { Software = new[] { x.Entry.ToItem() } };
                var r = await _main.RunActionAsync(card, false, parameter, confirmed: true);

                x.FailedVerb = verb;
                x.Installed = string.Empty;
                if (r is null)
                {
                    x.StateText = "Non lancé (poste occupé)";
                    x.State = PackageState.Annule;
                    _stopRequested = true;
                }
                else if (_main.IsSimulation)
                {
                    x.StateText = "Simulation : rien n'a été installé";
                    x.State = PackageState.Simulation;
                }
                else
                {
                    x.StateText = r.Message;
                    x.State = r.Status switch
                    {
                        ActionStatus.Reussi => PackageState.Reussi,
                        ActionStatus.ReussiAvecAvertissements => PackageState.AVerifier,
                        ActionStatus.Echec => PackageState.Echec,
                        _ => PackageState.Annule,
                    };
                    if (x.State == PackageState.Echec) failed++;
                    if (x.State == PackageState.Reussi) ok++;
                    // Annulation par le technicien, ou redémarrage demandé : on n'enchaîne pas.
                    if (r.Status == ActionStatus.Annule || r.RebootRequired) _stopRequested = true;
                }
                done++;
            }
            QueuePercent = 100;
            QueueText = $"Terminé · {ok} réussi(s), {failed} échec(s), {queue.Length - ok - failed} autre(s)";
            Message = failed > 0 ? "Des installations ont échoué : le détail est sur chaque ligne et dans le journal. « Réessayer les échecs » relance uniquement celles-ci." : string.Empty;
        }
        finally
        {
            QueueRunning = false;
            _stopRequested = false;
        }
    }

    /// <summary>Inventaire « winget list » : indique ce qui est déjà installé et si une mise à jour existe.</summary>
    private async Task InventoryAsync()
    {
        QueueRunning = true;
        try
        {
            Message = "Inventaire WinGet en cours…";
            var ctx = _main.Services.Runner.CreateReadContext("Inventaire des logiciels");
            var winget = ctx.Tools.FindWinget();
            if (winget is null) { Message = "WinGet est absent : utilisez la carte « Installer winget »."; return; }
            var o = await ctx.Exec(new ProcessSpec(winget, ["list", "--source", "winget", "--accept-source-agreements", "--disable-interactivity"])
            {
                Encoding = OutputEncoding.Utf8,
                ReadOnly = true,
                Timeout = TimeSpan.FromMinutes(2),
                QuietOutput = true,
            });
            if (o.ExitCode != 0) { Message = $"Inventaire impossible (WinGet 0x{o.ExitCode:X8})."; return; }
            int found = 0;
            foreach (var x in _all)
            {
                x.Installed = string.Empty;
                foreach (var line in o.Lines)
                {
                    var cols = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                    int i = Array.FindLastIndex(cols, c => c.Equals(x.WingetId, StringComparison.OrdinalIgnoreCase));
                    if (i < 0 || i + 1 >= cols.Length) continue;
                    var rest = cols.Skip(i + 1).Where(c => !c.Equals("winget", StringComparison.OrdinalIgnoreCase)).ToArray();
                    if (rest.Length is 1 or 2)
                    {
                        x.Installed = "Installé · version " + rest[0] + (rest.Length == 2 ? $" · mise à jour {rest[1]} disponible" : string.Empty);
                        found++;
                    }
                    break;
                }
            }
            Message = $"Inventaire terminé : {found} logiciel(s) du catalogue détecté(s). Un logiciel installé hors WinGet peut ne pas apparaître.";
        }
        catch (Exception ex)
        {
            Message = $"Inventaire impossible : {ex.Message}";
        }
        finally
        {
            QueueRunning = false;
        }
    }

    // --- Profils -----------------------------------------------------------------------

    private void Guard(Action a)
    {
        try { a(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException)
        {
            Message = ex.Message;
        }
    }

    private string RequireProfile()
    {
        var name = ProfileName.Trim();
        if (name.Length == 0) throw new ArgumentException("Indiquez le nom d'un profil.");
        return name;
    }

    private void ApplyProfile(string name)
    {
        if (!_store.Profiles.TryGetValue(name, out var ids)) throw new ArgumentException($"Le profil « {name} » n'existe pas.");
        ApplyIds(ids, quiet: false);
    }

    private void ApplyIds(IEnumerable<string> ids, bool quiet)
    {
        var wanted = ids.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var x in _all) x.IsSelected = wanted.Contains(x.WingetId);
        var missing = wanted.Where(id => _all.All(x => !x.WingetId.Equals(id, StringComparison.OrdinalIgnoreCase))).ToArray();
        if (quiet && missing.Length == 0) return;
        Message = missing.Length == 0
            ? $"{Selected.Count} logiciel(s) sélectionné(s)."
            : $"{Selected.Count} logiciel(s) sélectionné(s). Absents du catalogue, ignorés : {string.Join(", ", missing)}.";
    }

    private void SaveStore(string current)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ProfilesPath)!);
        var tmp = ProfilesPath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_store, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(tmp, ProfilesPath, overwrite: true);
        RefreshProfileNames(current);
    }

    private void SaveProfile()
    {
        var name = RequireProfile();
        if (_store.Profiles.ContainsKey(name) && !DialogService.Confirm("Profils", $"Remplacer le profil « {name} » par la sélection actuelle ?", "Remplacer")) return;
        _store.Profiles[name] = Selected.Select(x => x.WingetId).ToArray();
        SaveStore(name);
        Message = $"Profil « {name} » enregistré ({Selected.Count} logiciel(s)).";
    }

    private void DeleteProfile()
    {
        var name = RequireProfile();
        if (!_store.Profiles.ContainsKey(name)) throw new ArgumentException($"Le profil « {name} » n'existe pas.");
        if (_store.Profiles.Count <= 1) throw new ArgumentException("Le dernier profil ne peut pas être supprimé.");
        if (!DialogService.Confirm("Profils", $"Supprimer le profil « {name} » ?", "Supprimer", DialogKind.Danger)) return;
        _store.Profiles.Remove(name);
        if (_store.Default == name) _store.Default = _store.Profiles.Keys.First();
        SaveStore(_store.Default);
        Message = $"Profil « {name} » supprimé.";
    }

    private void SetDefaultProfile()
    {
        var name = RequireProfile();
        if (!_store.Profiles.ContainsKey(name)) throw new ArgumentException($"Enregistrez d'abord le profil « {name} ».");
        _store.Default = name;
        SaveStore(name);
        Message = $"« {name} » est maintenant coché à l'ouverture.";
    }

    private void ImportProfile()
    {
        var dlg = new OpenFileDialog { Filter = "Profil AtelierPC (*.json)|*.json" };
        if (dlg.ShowDialog() != true) return;
        var ids = JsonSerializer.Deserialize<string[]>(File.ReadAllText(dlg.FileName)) ?? throw new InvalidDataException("Profil vide.");
        ApplyIds(ids.Where(SoftwareCatalog.IsUsable), quiet: false);
        ProfileName = Path.GetFileNameWithoutExtension(dlg.FileName);
    }

    private void ExportProfile()
    {
        var dlg = new SaveFileDialog { Filter = "Profil AtelierPC (*.json)|*.json", FileName = string.IsNullOrWhiteSpace(ProfileName) ? "profil" : ProfileName };
        if (dlg.ShowDialog() != true) return;
        File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(Selected.Select(x => x.WingetId).ToArray(), new JsonSerializerOptions { WriteIndented = true }));
        Message = $"Sélection exportée : {dlg.FileName}";
    }

    // --- Préparation personnalisée ------------------------------------------------------

    private void Move(PlanStep? step, int delta)
    {
        if (step is null) return;
        int i = Plan.IndexOf(step), j = i + delta;
        if (i < 0 || j < 0 || j >= Plan.Count) return;
        Plan.Move(i, j);
    }

    private async Task RunPlanAsync()
    {
        var order = Plan.Where(s => s.Active).ToArray();
        if (order.Length == 0) { Message = "Cochez au moins une étape."; return; }
        var install = order.Any(s => s.Id == ActionIds.InstallSoftware);
        if (install && Selected.Count == 0) { Message = "L'étape d'installation est cochée mais aucun logiciel n'est sélectionné."; return; }

        var text = string.Join("\n", order.Select((s, i) => $"{i + 1}. {s.Label}"));
        if (install) text += $"\n\nLogiciels : {string.Join(", ", Selected.Select(x => x.Name))}";
        text += "\n\nLe poste sera modifié et fortement sollicité pendant les mesures. La suite s'arrête à la première étape qui n'est pas réussie.";
        if (_main.IsSimulation) text += "\n\nMode simulation actif : aucune modification ne sera réellement faite.";
        if (!DialogService.Confirm("Préparation personnalisée", text, "Lancer")) return;

        QueueRunning = true;
        _stopRequested = false;
        int done = 0;
        try
        {
            foreach (var step in order)
            {
                if (_stopRequested) break;
                QueueText = $"Étape {done + 1}/{order.Length} · {step.Label}";
                QueuePercent = 100.0 * done / order.Length;
                if (step.Id == ReportStep)
                {
                    var path = await _main.Reports.GenerateAsync(ReportScope.Complet);
                    if (path is null) { Message = "Rapport non créé : voir le journal."; return; }
                }
                else
                {
                    object? parameter = step.Id == ActionIds.InstallSoftware ? Selected.Select(x => x.Entry.ToItem()).ToList() : null;
                    var r = await _main.RunActionAsync(_main.Card(step.Id), false, parameter, confirmed: true);
                    if (r is null || r.Status != ActionStatus.Reussi || r.RebootRequired)
                    {
                        var why = r is null ? "non lancée" : r.RebootRequired ? "redémarrage nécessaire" : LogEntry.StatusLabel(r.Status).ToLowerInvariant();
                        Message = $"Préparation suspendue à l'étape « {step.Label} » ({why}). Vérifiez le résultat, puis relancez les étapes restantes.";
                        return;
                    }
                }
                done++;
            }
            Message = $"Préparation terminée : {done}/{order.Length} étape(s).";
        }
        finally
        {
            QueuePercent = 100.0 * done / order.Length;
            QueueText = $"{done}/{order.Length} étape(s) faites";
            QueueRunning = false;
        }
    }
}
