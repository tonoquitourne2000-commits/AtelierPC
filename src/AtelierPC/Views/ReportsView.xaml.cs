using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using AtelierPC.Core.Reports;
using AtelierPC.Services;
using AtelierPC.ViewModels;
using Microsoft.Win32;

namespace AtelierPC.Views;

public partial class ReportsView : UserControl, IComponentConnector
{
    private record Entry(string Path, SessionReport Report, string Label);

    private List<Entry> entries = new List<Entry>();

    private int revision;

    private ReportSession Session => (ReportSession)DataContext;

    public ReportsView()
    {
        InitializeComponent();
        Loaded += Reload;
    }

    private void History(object sender, RoutedEventArgs e)
    {
        try
        {
            MainViewModel.OpenInExplorer(Directory.CreateDirectory(Session.Main.Services.Paths.ReportsDir).FullName);
        }
        catch (Exception ex)
        {
            Result.Text = ex.Message;
        }
    }

    private void CopyLog(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(string.Join(Environment.NewLine, Session.Main.LiveLog.Select((LiveLogLine l) => l.Time + " " + l.Text)));
            Result.Text = "Journal copié.";
        }
        catch (Exception ex)
        {
            Result.Text = ex.Message;
        }
    }

    private async void Export(object sender, RoutedEventArgs e)
    {
        SessionReport report = Session.Snapshot();
        if (await Write(report))
        {
            await Session.Persist(report);
            Reload(sender, e);
        }
    }

    private async Task<bool> Write(SessionReport report)
    {
        try
        {
            SaveFileDialog dlg = new SaveFileDialog
            {
                InitialDirectory = Session.Main.Services.Paths.ReportFolder(report.Machine, report.Date),
                FileName = $"Intervention_{report.Date:yyyyMMdd_HHmmss}",
                Filter = "HTML autonome|*.html|PDF A4|*.pdf|Texte|*.txt|JSON|*.json|CSV du journal|*.csv"
            };
            if (dlg.ShowDialog() != true)
            {
                return false;
            }
            string format = Path.GetExtension(dlg.FileName).ToLowerInvariant();
            if (format == ".pdf")
            {
                await Task.Run(() =>
                {
                    ReportPdf.Save(report, dlg.FileName);
                });
            }
            else
            {
                string contents = await Task.Run(() => report.Render(format));
                await File.WriteAllTextAsync(dlg.FileName, contents, Encoding.UTF8);
            }
            Result.Text = "Enregistré · " + dlg.FileName;
            return true;
        }
        catch (Exception ex)
        {
            Result.Text = "Export impossible · " + ex.Message;
            return false;
        }
    }

    private void Reset(object sender, RoutedEventArgs e)
    {
        if (!Session.Main.IsBusy && MessageBox.Show("Vider le journal de session et les champs du dossier ? Les archives seront conservées.", "Nouveau dossier", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
        {
            Session.Reset();
            Operation.Clear();
            Customer.Clear();
            CaseNumber.Clear();
            Observations.Clear();
            Result.Text = "Nouveau dossier.";
        }
    }

    private async void Reload(object sender, RoutedEventArgs e)
    {
        int request = ++revision;
        try
        {
            string root = Session.Root;
            bool archived = Archived.IsChecked == true;
            int invalid = 0;
            List<Entry> list = await Task.Run(() =>
            {
                List<Entry> list2 = new List<Entry>();
                if (!Directory.Exists(root))
                {
                    return list2;
                }
                foreach (string item in Directory.EnumerateFiles(root, archived ? "*.archive" : "*.json"))
                {
                    try
                    {
                        if (new FileInfo(item).Length > 32000000)
                        {
                            throw new IOException();
                        }
                        SessionReport sessionReport = JsonSerializer.Deserialize<SessionReport>(File.ReadAllText(item));
                        if (sessionReport?.Lines == null || sessionReport.Lines.Any((SessionLine l) => l == null || l.Text == null))
                        {
                            throw new InvalidDataException();
                        }
                        string text = sessionReport.Lines.LastOrDefault()?.Text ?? "Sans opération";
                        list2.Add(new Entry(item, sessionReport, $"{sessionReport.Date:yyyy-MM-dd HH:mm} · {sessionReport.Machine} · {sessionReport.Serial} · {sessionReport.Folder} {sessionReport.Client} · {text.Substring(0, Math.Min(85, text.Length))} · {Path.GetFileNameWithoutExtension(item)}"));
                    }
                    catch (Exception)
                    {
                        invalid++;
                    }
                }
                return list2.OrderByDescending((Entry x) => x.Report.Date).ToList();
            });
            if (revision == request)
            {
                entries = list;
                SearchChanged(sender, null);
                string reportsRoot = Session.Main.Services.Paths.ReportsDir;
                int num = await Task.Run(() => Directory.Exists(reportsRoot) ? Directory.EnumerateFiles(reportsRoot, "*.partial", new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    AttributesToSkip = FileAttributes.ReparsePoint
                }).Count() : 0);
                if (invalid + num > 0)
                {
                    Result.Text = $"{invalid} archive(s) illisible(s) ou volumineuse(s) · {num} trace(s) de stabilité ouverte(s) ou interrompue(s).";
                }
            }
        }
        catch (Exception ex)
        {
            Result.Text = ex.Message;
        }
    }

    private void SearchChanged(object sender, TextChangedEventArgs e)
    {
        if (Past == null)
        {
            return;
        }
        Past.ItemsSource = entries.Where((Entry x) => Search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).All((string t) => x.Label.Contains(t, StringComparison.OrdinalIgnoreCase))).ToArray();
    }

    private void Preview(object sender, SelectionChangedEventArgs e)
    {
        if (Comparison != null)
        {
            Comparison.Text = string.Join("\n──────────────\n", from Entry x in Past.SelectedItems
                select x.Report.Render(".txt"));
        }
    }

    private async void ReExport(object sender, RoutedEventArgs e)
    {
        if (Past.SelectedItems.Count == 1 && Past.SelectedItem is Entry entry)
        {
            await Write(entry.Report);
        }
        else
        {
            Result.Text = "Sélectionnez un seul résultat.";
        }
    }

    private void Change(object sender, RoutedEventArgs e)
    {
        if (Past.SelectedItems.Count != 1 || !(Past.SelectedItem is Entry entry))
        {
            return;
        }
        try
        {
            switch (((Button)sender).Tag as string)
            {
            case "archive":
                File.Move(entry.Path, Path.ChangeExtension(entry.Path, (Archived.IsChecked == true) ? "json" : "archive"));
                break;
            case "rename":
            {
                string text = NewName.Text.Trim();
                if (text.Length == 0 || text.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                {
                    throw new ArgumentException("Nom non valide.");
                }
                File.Move(entry.Path, Path.Combine(Session.Root, text + Path.GetExtension(entry.Path)));
                break;
            }
            case "delete":
                if (MessageBox.Show("Supprimer définitivement cette entrée ?\n" + entry.Label, "Historique", MessageBoxButton.YesNo, MessageBoxImage.Exclamation, MessageBoxResult.No) == MessageBoxResult.Yes)
                {
                    File.Delete(entry.Path);
                }
                break;
            }
            Reload(sender, e);
        }
        catch (Exception ex)
        {
            Result.Text = ex.Message;
        }
    }
}
