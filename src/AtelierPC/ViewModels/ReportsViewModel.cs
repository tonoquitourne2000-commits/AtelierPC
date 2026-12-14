using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Reports;
using AtelierPC.Dialogs;
using AtelierPC.Services;
using Microsoft.Win32;

namespace AtelierPC.ViewModels;

/// <summary>Rapport HTML/PDF déjà enregistré sur la clé.</summary>
public sealed record SavedReport(string HtmlPath, string? PdfPath, DateTime Date, string Title, string Machine)
{
    public string Label => $"{Date:dd/MM/yyyy HH:mm} · {Machine}";
    public bool HasPdf => PdfPath is not null;
}

/// <summary>Synthèse d'intervention archivée (une par opération terminée, ou par export).</summary>
public sealed record ArchivedSession(string Path, SessionReport Report, string Label);

/// <summary>
/// Page Rapports : rapports de tests (complet et par composant) en HTML et PDF, liste des rapports
/// enregistrés, synthèse d'intervention (journal de la session) et historique des opérations.
/// </summary>
public sealed class ReportsViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly List<LiveLogLine> _journal = new();
    private readonly List<SavedReport> _saved = new();
    private readonly List<ArchivedSession> _archives = new();
    private DateTime? _start;
    private string _filter = string.Empty;
    private string _client = string.Empty;
    private string _folder = string.Empty;
    private string _notes = string.Empty;
    private bool _technical;
    private string _message = string.Empty;
    private string _search = string.Empty;
    private string _archiveSearch = string.Empty;
    private bool _showArchived;
    private ArchivedSession? _selectedArchive;
    private string _newName = string.Empty;
    private bool _working;

    public ReportsViewModel(MainViewModel main)
    {
        _main = main;
        GenerateCommand = new AsyncCommand(async p =>
        {
            if (p is string s && Enum.TryParse<ReportScope>(s, out var scope)) await GenerateAsync(scope);
        }, _ => !_working);
        OpenHtmlCommand = new RelayCommand(p => OpenDocument((p as SavedReport)?.HtmlPath));
        OpenPdfCommand = new RelayCommand(p => OpenDocument((p as SavedReport)?.PdfPath), p => p is SavedReport { HasPdf: true });
        ShowInFolderCommand = new RelayCommand(p => MainViewModel.OpenInExplorer((p as SavedReport)?.HtmlPath ?? _main.Services.Paths.ReportsDir));
        DeleteReportCommand = new RelayCommand(p => { if (p is SavedReport r) DeleteReport(r); });
        RefreshCommand = new AsyncCommand(RefreshAsync);
        ExportSessionCommand = new AsyncCommand(ExportSessionAsync);
        NewSessionCommand = new RelayCommand(NewSession, () => !_main.IsBusy);
        CopyLogCommand = new RelayCommand(CopyLog);
        ReExportCommand = new AsyncCommand(async () => { if (_selectedArchive is { } a) await ExportAsync(a.Report); }, () => _selectedArchive is not null);
        ArchiveCommand = new RelayCommand(() => ChangeArchive("archive"), () => _selectedArchive is not null);
        RenameCommand = new RelayCommand(() => ChangeArchive("rename"), () => _selectedArchive is not null && !string.IsNullOrWhiteSpace(_newName));
        DeleteArchiveCommand = new RelayCommand(() => ChangeArchive("delete"), () => _selectedArchive is not null);
    }

    public MainViewModel Main => _main;

    public ICommand GenerateCommand { get; }
    public ICommand OpenHtmlCommand { get; }
    public ICommand OpenPdfCommand { get; }
    public ICommand ShowInFolderCommand { get; }
    public ICommand DeleteReportCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand ExportSessionCommand { get; }
    public ICommand NewSessionCommand { get; }
    public ICommand CopyLogCommand { get; }
    public ICommand ReExportCommand { get; }
    public ICommand ArchiveCommand { get; }
    public ICommand RenameCommand { get; }
    public ICommand DeleteArchiveCommand { get; }

    public ObservableCollection<SavedReport> Saved { get; } = new();
    public ObservableCollection<ArchivedSession> Archives { get; } = new();

    /// <summary>Filtre de la synthèse d'intervention sur une opération (bouton « Rapport… » des cartes).</summary>
    public string Filter { get => _filter; set => Set(ref _filter, value ?? string.Empty); }
    public string Client { get => _client; set => Set(ref _client, value ?? string.Empty); }
    public string Folder { get => _folder; set => Set(ref _folder, value ?? string.Empty); }
    public string Notes { get => _notes; set => Set(ref _notes, value ?? string.Empty); }
    public bool Technical { get => _technical; set => Set(ref _technical, value); }
    public string Message { get => _message; set { if (Set(ref _message, value)) OnPropertyChanged(nameof(HasMessage)); } }
    public bool HasMessage => !string.IsNullOrEmpty(_message);
    public bool Working { get => _working; private set { if (Set(ref _working, value)) CommandManager.InvalidateRequerySuggested(); } }

    public string Search { get => _search; set { if (Set(ref _search, value ?? string.Empty)) ApplySearch(); } }
    public string ArchiveSearch { get => _archiveSearch; set { if (Set(ref _archiveSearch, value ?? string.Empty)) ApplyArchiveSearch(); } }
    public bool ShowArchived { get => _showArchived; set { if (Set(ref _showArchived, value)) _ = RefreshAsync(); } }
    public string NewName { get => _newName; set => Set(ref _newName, value ?? string.Empty); }

    public ArchivedSession? SelectedArchive
    {
        get => _selectedArchive;
        set { if (Set(ref _selectedArchive, value)) OnPropertyChanged(nameof(Preview)); }
    }

    public string Preview => _selectedArchive?.Report.Render(".txt") ?? string.Empty;

    private string HistoryRoot => Path.Combine(_main.Services.Paths.ReportsDir, "Historique");

    // --- Journal de session -------------------------------------------------------------

    /// <summary>Reçoit chaque ligne du journal en direct ; à chaque fin d'opération, archive une synthèse.</summary>
    public void Add(LogEntry e, LiveLogLine line)
    {
        if (e.Level == LogLevel.Start) _start = e.Time;
        if (e.Level == LogLevel.End && _start is { } begin)
            line = line with { Text = $"{line.Text} · début {begin:HH:mm:ss} · durée {FormatDuration(e.Time - begin)}" };
        _journal.Add(line);
        if (e.Level != LogLevel.End) return;
        _start = null;
        var report = Snapshot(technical: false, full: true) with { Lines = [new SessionLine(line.Time, line.Kind, line.Text)], Notes = string.Empty };
        _ = PersistAsync(report);
    }

    private static string FormatDuration(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes:00} min" : t.TotalMinutes >= 1 ? $"{t.Minutes} min {t.Seconds:00} s" : $"{t.Seconds} s";

    public SessionReport Snapshot(bool? technical = null, bool full = false)
    {
        bool detail = technical ?? _technical;
        var sys = _main.System;
        var brand = _main.Services.Settings.Brand;
        var lines = _journal
            .Where(l => (detail || l.Text.StartsWith("■ ", StringComparison.Ordinal)) && (full || l.Action.Contains(_filter.Trim(), StringComparison.OrdinalIgnoreCase)))
            .Select(l => new SessionLine(l.Time, l.Kind, l.Text)).ToArray();
        return new SessionReport(DateTime.Now, _client, _folder, _main.Technician, _main.MachineName, sys?.Manufacturer, sys?.Model, sys?.SerialNumber, sys?.OsCaption, _notes, detail, _main.IsSimulation, lines)
        {
            Company = string.IsNullOrWhiteSpace(brand.Company) ? brand.AppName : brand.Company,
            BrandLines = string.Join("\n", new[] { brand.Tagline, brand.Contact }.Where(s => !string.IsNullOrWhiteSpace(s))),
        };
    }

    private async Task PersistAsync(SessionReport report)
    {
        try
        {
            var root = HistoryRoot;
            await Task.Run(() =>
            {
                Directory.CreateDirectory(root);
                var file = Path.Combine(root, $"{report.Date:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.json");
                File.WriteAllText(file + ".tmp", report.Render(".json"));
                File.Move(file + ".tmp", file);
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _main.Services.Logger.Write(LogLevel.Warn, "Historique", $"Archive non écrite : {ex.Message}");
        }
    }

    private void NewSession()
    {
        if (!DialogService.Confirm("Nouveau dossier", "Vider le journal de la session et les champs du dossier ? Les rapports et archives restent sur la clé.", "Vider")) return;
        Filter = Notes = Folder = Client = string.Empty;
        _journal.Clear();
        _main.LiveLog.Clear();
        Message = "Nouveau dossier.";
    }

    private void CopyLog()
    {
        try
        {
            Clipboard.SetText(string.Join(Environment.NewLine, _main.LiveLog.Select(l => $"{l.Time} {l.Text}")));
            Message = "Journal copié dans le presse-papiers.";
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException)
        {
            Message = $"Copie impossible : {ex.Message}";
        }
    }

    private async Task ExportSessionAsync()
    {
        var report = Snapshot();
        if (await ExportAsync(report)) await PersistAsync(report);
        await RefreshAsync();
    }

    private async Task<bool> ExportAsync(SessionReport report)
    {
        try
        {
            var dlg = new SaveFileDialog
            {
                InitialDirectory = _main.Services.Paths.ReportFolder(report.Machine, report.Date),
                FileName = $"Intervention_{report.Date:yyyyMMdd_HHmmss}",
                Filter = "Page HTML|*.html|PDF A4|*.pdf|Texte|*.txt|JSON|*.json|Journal CSV|*.csv",
            };
            if (dlg.ShowDialog() != true) return false;
            var ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
            if (ext == ".pdf") await Task.Run(() => ReportPdf.Save(report, dlg.FileName));
            else
            {
                var text = await Task.Run(() => report.Render(ext));
                await File.WriteAllTextAsync(dlg.FileName, text, new UTF8Encoding(false));
            }
            Message = $"Enregistré : {dlg.FileName}";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Message = $"Export impossible : {ex.Message}";
            return false;
        }
    }

    // --- Rapports de tests ------------------------------------------------------------

    /// <summary>
    /// Crée le rapport demandé en HTML et en PDF dans Rapports\&lt;date&gt;_&lt;PC&gt;, l'ouvre, et renvoie le chemin HTML
    /// (null en cas d'échec, avec le message affiché et journalisé).
    /// </summary>
    public async Task<string?> GenerateAsync(ReportScope scope)
    {
        if (_working) return null;
        Working = true;
        var log = _main.Services.Logger;
        var title = $"Rapport {TestReport.ScopeLabel(scope).ToLowerInvariant()}";
        try
        {
            Message = "Création du rapport…";
            var paths = _main.Services.Paths;
            var machine = _main.MachineName;
            var inputs = new ReportInputs
            {
                Machine = machine,
                Technician = _main.Technician,
                Client = _client,
                Folder = _folder,
                Notes = _notes,
                System = _main.System,
                Bench = new BenchStore(paths).Load(machine),
                Smart = DiskActions.LoadSummary(paths, machine),
                Operations = _journal.Where(l => l.Text.StartsWith("■ ", StringComparison.Ordinal)).Select(l => new SessionLine(l.Time, l.Kind, l.Text)).ToArray(),
                Brand = _main.Services.Settings.Brand,
                Simulation = _main.IsSimulation,
                Now = DateTime.Now,
            };
            var report = TestReport.Build(scope, inputs);
            var dir = paths.ReportFolder(machine, report.Generated);
            var stem = Path.Combine(dir, report.FileStem);
            string html = stem + ".html", pdf = stem + ".pdf";
            await Task.Run(() =>
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(html, report.ToHtml(), new UTF8Encoding(false));
                File.WriteAllText(stem + ".json", report.ToJson(), new UTF8Encoding(false));
                ReportPdf.Save(report, pdf);
            });
            log.Write(LogLevel.Ok, title, $"{report.Verdict} · {html}");
            Message = $"Rapport créé (HTML et PDF) : {html}";
            await RefreshAsync();
            OpenDocument(html);
            return html;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            log.Write(LogLevel.Error, title, $"Rapport non créé : {ex.Message}");
            Message = $"Rapport non créé : {ex.Message}";
            return null;
        }
        finally
        {
            Working = false;
        }
    }

    /// <summary>Relit les rapports HTML/PDF et l'historique des opérations enregistrés sur la clé.</summary>
    public async Task RefreshAsync()
    {
        var reportsDir = _main.Services.Paths.ReportsDir;
        var history = HistoryRoot;
        bool archived = _showArchived;
        int unreadable = 0;
        var (saved, archives) = await Task.Run(() =>
        {
            var reports = new List<SavedReport>();
            var sessions = new List<ArchivedSession>();
            var opts = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = true };
            if (Directory.Exists(reportsDir))
            {
                foreach (var f in Directory.EnumerateFiles(reportsDir, "*.html", opts))
                {
                    if (f.StartsWith(history, StringComparison.OrdinalIgnoreCase)) continue;
                    var pdf = Path.ChangeExtension(f, ".pdf");
                    var folder = Path.GetFileName(Path.GetDirectoryName(f)) ?? string.Empty;
                    var machine = folder.Length > 11 && folder[10] == '_' ? folder[11..] : folder;
                    reports.Add(new SavedReport(f, File.Exists(pdf) ? pdf : null, File.GetLastWriteTime(f), Describe(Path.GetFileNameWithoutExtension(f)), machine));
                }
            }
            if (Directory.Exists(history))
            {
                foreach (var f in Directory.EnumerateFiles(history, archived ? "*.archive" : "*.json"))
                {
                    try
                    {
                        if (new FileInfo(f).Length > 32_000_000) throw new IOException("trop volumineux");
                        var r = JsonSerializer.Deserialize<SessionReport>(File.ReadAllText(f));
                        if (r?.Lines is null || r.Lines.Any(l => l?.Text is null)) throw new InvalidDataException();
                        var last = r.Lines.LastOrDefault()?.Text ?? "Sans opération";
                        sessions.Add(new ArchivedSession(f, r, $"{r.Date:yyyy-MM-dd HH:mm} · {r.Machine} · {r.Folder} {r.Client} · {last[..Math.Min(90, last.Length)]}"));
                    }
                    catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or UnauthorizedAccessException)
                    {
                        unreadable++;
                    }
                }
            }
            return (reports.OrderByDescending(r => r.Date).ToList(), sessions.OrderByDescending(s => s.Report.Date).ToList());
        });
        _saved.Clear(); _saved.AddRange(saved);
        _archives.Clear(); _archives.AddRange(archives);
        ApplySearch();
        ApplyArchiveSearch();
        if (unreadable > 0) Message = $"{unreadable} archive(s) illisible(s) ignorée(s).";
    }

    /// <summary>Titre lisible d'après le nom de fichier (Rapport_memoire_143012 → « Rapport mémoire vive »).</summary>
    public static string Describe(string stem)
    {
        var lower = stem.ToLowerInvariant();
        string kind = lower switch
        {
            _ when lower.StartsWith("rapport_complet") => "Rapport complet des tests",
            _ when lower.StartsWith("rapport_processeur") => "Rapport processeur",
            _ when lower.StartsWith("rapport_carte_graphique") => "Rapport carte graphique",
            _ when lower.StartsWith("rapport_memoire") => "Rapport mémoire vive",
            _ when lower.StartsWith("rapport_stockage") => "Rapport stockage",
            _ when lower.StartsWith("diagnostic_complet") => "Diagnostic complet du PC",
            _ when lower.StartsWith("sante_disques") => "Santé des disques (SMART)",
            _ when lower.StartsWith("surface") => "Analyse de surface",
            _ when lower.StartsWith("intervention") => "Synthèse d'intervention",
            _ => stem.Replace('_', ' '),
        };
        return kind;
    }

    private void ApplySearch()
    {
        var terms = _search.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Saved.Clear();
        foreach (var r in _saved.Where(r => terms.All(t => $"{r.Title} {r.Label} {r.HtmlPath}".Contains(t, StringComparison.CurrentCultureIgnoreCase))))
            Saved.Add(r);
    }

    private void ApplyArchiveSearch()
    {
        var terms = _archiveSearch.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Archives.Clear();
        foreach (var a in _archives.Where(a => terms.All(t => a.Label.Contains(t, StringComparison.CurrentCultureIgnoreCase))))
            Archives.Add(a);
    }

    private void DeleteReport(SavedReport r)
    {
        if (!DialogService.Confirm("Supprimer le rapport", $"Supprimer définitivement « {r.Title} » du {r.Label} (HTML et PDF) ?", "Supprimer", DialogKind.Danger)) return;
        try
        {
            File.Delete(r.HtmlPath);
            if (r.PdfPath is not null) File.Delete(r.PdfPath);
            var json = Path.ChangeExtension(r.HtmlPath, ".json");
            if (File.Exists(json)) File.Delete(json);
            _saved.Remove(r);
            ApplySearch();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message = $"Suppression impossible : {ex.Message}";
        }
    }

    private void ChangeArchive(string what)
    {
        if (_selectedArchive is not { } a) return;
        try
        {
            switch (what)
            {
                case "archive":
                    File.Move(a.Path, Path.ChangeExtension(a.Path, _showArchived ? "json" : "archive"));
                    break;
                case "rename":
                    var name = _newName.Trim();
                    if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new ArgumentException("Nom de fichier non valide.");
                    File.Move(a.Path, Path.Combine(HistoryRoot, name + Path.GetExtension(a.Path)));
                    NewName = string.Empty;
                    break;
                case "delete":
                    if (!DialogService.Confirm("Historique", $"Supprimer définitivement cette entrée ?\n{a.Label}", "Supprimer", DialogKind.Danger)) return;
                    File.Delete(a.Path);
                    break;
            }
            SelectedArchive = null;
            _ = RefreshAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Message = ex.Message;
        }
    }

    /// <summary>Ouvre un document produit par AtelierPC avec l'application par défaut (navigateur, lecteur PDF).</summary>
    public static void OpenDocument(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MainViewModel.OpenInExplorer(path);
        }
    }
}
