using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Reports;
using AtelierPC.Services;
using AtelierPC.ViewModels;
using Microsoft.Win32;

namespace AtelierPC.Views;

public partial class CatalogueView : UserControl, IComponentConnector, IStyleConnector
{
    public record Stage(string Id, string Label)
    {
        public bool Active { get; set; }
    }

    private readonly List<PackageRow> all = new List<PackageRow>();

    private ProfileStore store = new ProfileStore();

    private string path = "";

    private string loaded = "";

    private static bool running;

    private static bool stop;

    private readonly ObservableCollection<Stage> steps = new ObservableCollection<Stage>
    {
        new Stage("logiciels-installer", "Installer la sélection du catalogue"),
        new Stage("windows-update", "Windows Update et pilotes proposés"),
        new Stage("winget-mettre-a-jour", "Mettre à jour les logiciels WinGet"),
        new Stage("defender-mettre-a-jour", "Actualiser Microsoft Defender"),
        new Stage("pc", "Afficher Ce PC"),
        new Stage("barre-taches-gauche", "Aligner la barre à gauche"),
        new Stage("clic-droit-classique", "Activer le clic droit classique"),
        new Stage("visionneuse-photos", "Visionneuse Windows"),
        new Stage("test-processeur", "Benchmark CPU"),
        new Stage("test-memoire", "Benchmark RAM"),
        new Stage("smart-analyser", "Diagnostic S.M.A.R.T."),
        new Stage("test-carte-graphique", "Benchmark GPU"),
        new Stage("report", "Créer les rapports HTML et PDF de session")
    };

    private PreparationViewModel VM => (PreparationViewModel)DataContext;

    public CatalogueView()
    {
        InitializeComponent();
        Plan.ItemsSource = steps;
    }

    private void Init(object sender, RoutedEventArgs e)
    {
        if (all.Count > 0)
        {
            return;
        }
        try
        {
            KitPaths paths = VM.Main.Services.Paths;
            path = Path.Combine(paths.DataRoot, "profils-fh.json");
            if (File.Exists(path))
            {
                store = JsonSerializer.Deserialize<ProfileStore>(File.ReadAllText(path)) ?? throw new InvalidDataException();
            }
            string text = Path.Combine(paths.ConfigDir, "catalogue.json");
            PackageInfo[] second = (File.Exists(text) ? (JsonSerializer.Deserialize<PackageInfo[]>(File.ReadAllText(text)) ?? Array.Empty<PackageInfo>()) : Array.Empty<PackageInfo>());
            all.AddRange(from x in (from x in VM.Main.Services.Settings.Software.Select((SoftwareItem x) => new PackageInfo(x.Name, x.WingetId, "Mes logiciels")).Concat(second)
                    where AppSettings.IsValidWingetId(x.WingetId) && char.IsAsciiLetterOrDigit(x.WingetId[0])
                    select x).DistinctBy((PackageInfo x) => x.WingetId, StringComparer.OrdinalIgnoreCase)
                select new PackageRow(x));
            Category.ItemsSource = new string[1] { "Toutes catégories" }.Concat(all.Select((PackageRow x) => x.Category).Distinct());
            Category.SelectedIndex = 0;
            Refresh(store.Default);
            if (store.Profiles.TryGetValue(store.Default, out string[] value))
            {
                Apply(value);
            }
            Filter(sender, e);
        }
        catch (Exception ex)
        {
            Message.Text = ex.Message;
        }
    }

    private void Refresh(string name)
    {
        Profiles.ItemsSource = store.Profiles.Keys.ToArray();
        Profiles.Text = (loaded = name);
    }

    private void Apply(string[] ids)
    {
        if (ids.Any((string id) => !all.Any((PackageRow x) => x.Item.WingetId.Equals(id, StringComparison.OrdinalIgnoreCase))))
        {
            throw new InvalidDataException("Identifiant absent du catalogue. Profil non appliqué.");
        }
        foreach (PackageRow item in all)
        {
            item.Selected = ids.Contains(item.Item.WingetId, StringComparer.OrdinalIgnoreCase);
        }
        Message.Text = $"{ids.Length} logiciels sélectionnés, filtres compris.";
        Filter(this, new RoutedEventArgs());
    }

    private void Filter(object sender, RoutedEventArgs e)
    {
        if (Rows != null)
        {
            Rows.ItemsSource = all.Where((PackageRow x) => (Category.SelectedIndex <= 0 || x.Category == Category.SelectedItem as string) && (Chosen.IsChecked != true || x.Selected) && (x.Item.Name + " " + x.Detail).Contains(Query.Text, StringComparison.OrdinalIgnoreCase)).ToList();
        }
    }

    private void Toggle(object sender, RoutedEventArgs e)
    {
        bool flag = ((Button)sender).Tag as string == "yes";
        IEnumerable<PackageRow> enumerable;
        if (!flag)
        {
            enumerable = all.AsEnumerable();
        }
        else
        {
            IEnumerable<PackageRow> enumerable2 = Rows.Items.Cast<PackageRow>();
            enumerable = enumerable2;
        }
        foreach (PackageRow item in enumerable)
        {
            item.Selected = flag;
        }
        Filter(sender, e);
    }

    private void Manage(object sender, RoutedEventArgs e)
    {
        try
        {
            string text = Profiles.Text.Trim();
            Dictionary<string, string[]> profiles = store.Profiles;
            string[] value = (from x in all
                where x.Selected
                select x.Item.WingetId).ToArray();
            string text2 = ((Button)sender).Tag as string;
            if (!(text2 == "export"))
            {
                if (text2 == "import")
                {
                    OpenFileDialog openFileDialog = new OpenFileDialog
                    {
                        Filter = "Profil JSON|*.json"
                    };
                    if (openFileDialog.ShowDialog() == true)
                    {
                        Apply(JsonSerializer.Deserialize<string[]>(File.ReadAllText(openFileDialog.FileName)) ?? throw new InvalidDataException());
                        Profiles.Text = Path.GetFileNameWithoutExtension(openFileDialog.FileName);
                    }
                    return;
                }
                if (text == "")
                {
                    throw new ArgumentException("Indiquez un nom de profil.");
                }
                switch ((string)((Button)sender).Tag)
                {
                case "load":
                    Apply(profiles[text]);
                    loaded = text;
                    return;
                case "save":
                    if (profiles.ContainsKey(text) && MessageBox.Show("Remplacer ce profil ?", "Profils", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                    {
                        return;
                    }
                    profiles[text] = value;
                    break;
                case "delete":
                    if (profiles.Count <= 1 || MessageBox.Show("Supprimer ce profil ?", "Profils", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                    {
                        return;
                    }
                    profiles.Remove(text);
                    text = profiles.Keys.First();
                    break;
                case "rename":
                    if (profiles.ContainsKey(text))
                    {
                        throw new ArgumentException("Ce nom existe déjà.");
                    }
                    profiles[text] = profiles[loaded];
                    profiles.Remove(loaded);
                    if (store.Default == loaded)
                    {
                        store.Default = text;
                    }
                    break;
                case "default":
                    Apply(profiles[text]);
                    store.Default = text;
                    break;
                }
                if (!profiles.ContainsKey(store.Default))
                {
                    store.Default = text;
                }
                File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(store));
                File.Move(path + ".tmp", path, overwrite: true);
                Refresh(text);
                Apply(profiles[text]);
            }
            else
            {
                SaveFileDialog saveFileDialog = new SaveFileDialog
                {
                    Filter = "Profil JSON|*.json"
                };
                if (saveFileDialog.ShowDialog() == true)
                {
                    File.WriteAllText(saveFileDialog.FileName, JsonSerializer.Serialize(value));
                }
            }
        }
        catch (Exception ex)
        {
            Message.Text = ex.Message;
        }
    }

    private void Stop(object sender, RoutedEventArgs e)
    {
        stop = true;
    }

    private async void Inventory(object sender, RoutedEventArgs e)
    {
        if (running || VM.Main.IsBusy)
        {
            return;
        }
        running = true;
        try
        {
            Message.Text = "Inventaire WinGet en cours…";
            ActionContext actionContext = VM.Main.Services.Runner.CreateReadContext("Inventaire");
            string fileName = actionContext.Tools.FindWinget() ?? throw new IOException("WinGet absent.");
            ProcessOutcome processOutcome = await actionContext.Exec(new ProcessSpec(fileName, new string[4] { "list", "--source", "winget", "--disable-interactivity" })
            {
                Encoding = OutputEncoding.Utf8,
                ReadOnly = true,
                Timeout = TimeSpan.FromMinutes(2L),
                QuietOutput = true
            });
            if (processOutcome.ExitCode != 0)
            {
                throw new IOException($"Inventaire indisponible (0x{processOutcome.ExitCode:X8}).");
            }
            foreach (PackageRow x in all)
            {
                x.Version = "Non identifié par WinGet";
                foreach (string line in processOutcome.Lines)
                {
                    string[] array = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                    int num = Array.FindLastIndex(array, (string c) => c.Equals(x.Item.WingetId, StringComparison.OrdinalIgnoreCase));
                    if (num >= 0 && num + 1 < array.Length)
                    {
                        string[] array2 = (from c in array.Skip(num + 1)
                            where !c.Equals("winget", StringComparison.OrdinalIgnoreCase)
                            select c).ToArray();
                        int num2 = array2.Length;
                        if ((uint)(num2 - 1) <= 1u)
                        {
                            x.Version = "Installé · " + array2[0] + ((array2.Length == 2) ? (" · disponible " + array2[1]) : "");
                        }
                        break;
                    }
                }
            }
            Message.Text = "Inventaire terminé. Un identifiant tronqué ou absent ne prouve pas une absence.";
        }
        catch (Exception ex)
        {
            Message.Text = ex.Message;
        }
        finally
        {
            running = false;
        }
    }

    private async void Install(object sender, RoutedEventArgs e)
    {
        if (running || VM.Main.IsBusy)
        {
            return;
        }
        Button b = (Button)sender;
        string verb = (b.Tag as string) ?? "install";
        if (verb == "remove" && !(b.DataContext is PackageRow))
        {
            return;
        }
        PackageRow[] queue = ((!(b.DataContext is PackageRow packageRow)) ? all.Where((PackageRow packageRow3) =>
        {
            if (!(b.Tag as string == "retry"))
            {
                return packageRow3.Selected;
            }
            return packageRow3.Status == "Échec" && packageRow3.FailedVerb == "install";
        }).ToArray() : new PackageRow[1] { packageRow });
        if (queue.Length == 0)
        {
            Message.Text = "Aucun logiciel à installer.";
            return;
        }
        string text = verb;
        string text2;
        if (text == "remove")
        {
            text2 = "DÉSINSTALLER";
        }
        else
        {
            text2 = ((!(text == "update")) ? "Installer" : "Mettre à jour");
        }
        string text3 = text2;
        if (MessageBox.Show(text3 + " les logiciels suivants, y compris les éléments masqués par le filtre ?\n" + string.Join(", ", queue.Select((PackageRow packageRow3) => packageRow3.Item.Name + " [" + packageRow3.Item.WingetId + "]")), text3, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            return;
        }
        running = true;
        stop = false;
        try
        {
            PackageRow[] array = queue;
            for (int num = 0; num < array.Length; num++)
            {
                array[num].Status = "En attente";
            }
            for (int i = 0; i < queue.Length; i++)
            {
                PackageRow x = queue[i];
                if (stop)
                {
                    x.Status = "Annulée";
                    continue;
                }
                x.Status = "En cours";
                Message.Text = $"{i + 1}/{queue.Length} · {x.Item.Name}";
                VM.Main.CloseResultCommand.Execute(null);
                text2 = verb;
                if ((!(text2 == "update") && !(text2 == "remove")) || 1 == 0)
                {
                    await VM.Main.RunActionAsync(VM.InstallCard, undo: false, new SoftwareItem[1] { x.Item });
                }
                else
                {
                    await VM.Main.RunActionAsync(VM.Main.Card((verb == "update") ? "catalogue-update" : "catalogue-remove"), undo: false, new ActionInputs
                    {
                        Software = new[] { x.Item }
                    });
                }
                x.FailedVerb = ((verb == "retry") ? "install" : verb);
                x.Version = "";
                MainViewModel main = VM.Main;
                PackageRow packageRow2 = x;
                if (!main.ResultVisible)
                {
                    text2 = "Non lancée";
                }
                else
                {
                    text = ((!main.IsSimulation) ? (main.ResultKind switch
                    {
                        "ok" => "Réussie", 
                        "error" => "Échec", 
                        "warn" => "À vérifier", 
                        _ => "Annulée", 
                    }) : "Simulation");
                    text2 = text;
                }
                packageRow2.Status = text2;
                if (!main.ResultVisible || main.ResultKind == "muted" || main.ResultMessage.Contains("redémarrage", StringComparison.OrdinalIgnoreCase))
                {
                    stop = true;
                }
            }
            Message.Text = "File terminée · consultez le journal pour les codes de retour.";
        }
        catch (Exception ex)
        {
            Message.Text = ex.Message;
        }
        finally
        {
            running = false;
        }
    }

    private void DragStep(object sender, MouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed && !running && sender is TextBlock textBlock)
        {
            DragDrop.DoDragDrop((DependencyObject)(object)textBlock, textBlock.DataContext, DragDropEffects.Move);
        }
    }

    private void DropStep(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(typeof(Stage)) is Stage item)
        {
            object originalSource = e.OriginalSource;
            DependencyObject val = (DependencyObject)((originalSource is DependencyObject) ? originalSource : null);
            if (val != null && ItemsControl.ContainerFromElement(Plan, val) is ListBoxItem { DataContext: Stage dataContext } && steps.Contains(item))
            {
                steps.Move(steps.IndexOf(item), steps.IndexOf(dataContext));
            }
        }
    }

    private async void Prepare(object sender, RoutedEventArgs e)
    {
        MainViewModel main = VM.Main;
        if (running || main.IsBusy || main.IsSimulation)
        {
            Message.Text = "Poste occupé ou simulation active.";
            return;
        }
        Stage[] order = steps.Where((Stage s) => s.Active).ToArray();
        List<SoftwareItem> selection = (from packageRow in all
            where packageRow.Selected
            select packageRow.Item).ToList();
        if (order.Length == 0)
        {
            Message.Text = "Cochez les étapes souhaitées.";
            return;
        }
        string text = string.Join("\n", order.Select((Stage s) => s.Label));
        if (order.Any((Stage s) => s.Id == "logiciels-installer"))
        {
            if (selection.Count == 0)
            {
                Message.Text = "Sélection vide.";
                return;
            }
            text = text + "\n" + string.Join(", ", selection.Select((SoftwareItem s) => s.Name));
        }
        if (MessageBox.Show(text + "\nModifications du système et charge possibles. Continuer ?", "Préparation", MessageBoxButton.YesNo, MessageBoxImage.Exclamation, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            return;
        }
        running = true;
        stop = false;
        try
        {
            int done = 0;
            Stage[] array = order;
            foreach (Stage step in array)
            {
                if (stop || main.IsSimulation)
                {
                    break;
                }
                Message.Text = $"Étape {done + 1}/{order.Length} · {step.Label} · reste {order.Length - done - 1}";
                if (step.Id == "pc")
                {
                    DesktopRow desktopRow = main.Personalization.Icons[0];
                    main.Personalization.ChangeIcons(desktopRow, show: true);
                    desktopRow.Read();
                    if (desktopRow.State != "Visible")
                    {
                        throw new IOException("Ce PC · " + desktopRow.State);
                    }
                }
                else if (step.Id == "report")
                {
                    SessionReport r = main.Reports.Snapshot(false, full: true);
                    string prefix = Path.Combine(main.Services.Paths.ReportFolder(main.MachineName, r.Date), "Preparation_" + r.Date.ToString("HHmmss_fff"));
                    await File.WriteAllTextAsync(prefix + ".html", r.Render(".html"));
                    await Task.Run(() =>
                    {
                        ReportPdf.Save(r, prefix + ".pdf");
                    });
                    await main.Reports.Persist(r);
                }
                else
                {
                    main.CloseResultCommand.Execute(null);
                    await main.RunActionAsync(main.Card(step.Id), undo: false, (step.Id == "logiciels-installer") ? selection : null);
                    if (!main.ResultVisible || main.ResultKind != "ok" || main.ResultMessage.Contains("redémarrage", StringComparison.OrdinalIgnoreCase))
                    {
                        Message.Text = "Préparation suspendue · " + step.Label + " · vérifier le résultat.";
                        return;
                    }
                }
                done++;
            }
            Message.Text = $"Fin de préparation · {done}/{order.Length} étapes.";
        }
        catch (Exception ex)
        {
            Message.Text = "Préparation interrompue · " + ex.Message;
        }
        finally
        {
            running = false;
        }
    }
}
