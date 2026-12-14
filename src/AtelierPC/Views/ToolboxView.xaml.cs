using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AtelierPC.Core.Actions;
using AtelierPC.Core.Execution;
using AtelierPC.Services;
using AtelierPC.ViewModels;
using Microsoft.Win32;
using ZXing;
using ZXing.QrCode;
using ZXing.Rendering;

namespace AtelierPC.Views;

public partial class ToolboxView : UserControl, IComponentConnector
{
    public record ProcessLine(int PID, string Nom, double? CPU, double RAM_Mio, DateTime? Début);

    public record ServiceLine(string Nom, string Description, string État, string Démarrage);

    public record ScreenItem(string Label, string? External, int Value);

    private record Candidate(string FilePath, long Size, DateTime Modified)
    {
        public string Label => $"{Size / 1024:N0} Kio · {FilePath}";

        public bool Valid()
        {
            if (ToolRules.Eligible(FilePath, DateTime.UtcNow.AddDays(-7.0)) && !File.GetAttributes(Path.GetDirectoryName(FilePath)).HasFlag(FileAttributes.ReparsePoint) && new FileInfo(FilePath).Length == Size)
            {
                return File.GetLastWriteTimeUtc(FilePath) == Modified;
            }
            return false;
        }
    }

    private readonly MainViewModel main;

    private readonly DispatcherTimer timer = new DispatcherTimer
    {
        Interval = TimeSpan.FromSeconds(30L)
    };

    private TimeSpan light;

    private TimeSpan dark;

    private bool? lastDark;

    public ToolboxView(MainViewModel vm)
    {
        //IL_0001: Unknown result type (might be due to invalid IL or missing references)
        //IL_0006: Unknown result type (might be due to invalid IL or missing references)
        //IL_0019: Expected Obj, but got Unknown
        main = vm;
        InitializeComponent();
        foreach (string key in LocalFiles.Configs.Keys)
        {
            Check(BackupItems, key, key);
        }
        Group.ItemsSource = new string[2] { "Aucune sélection", "Tous" }.Concat(Tweak.All.Select((Tweak t) => t.Group).Distinct());
        Group.SelectedIndex = 0;
        Scan();
        timer.Tick += async (object? _, EventArgs _) =>
        {
            if (!main.IsBusy && !main.IsSimulation && !main.RunsAsDifferentUser)
            {
                bool target = ToolRules.Dark(DateTime.Now.TimeOfDay, light, dark);
                if (lastDark != target)
                {
                    await Run("Thème programmé", null, async (CancellationToken cancellationToken) =>
                    {
                        await Task.Run(() =>
                        {
                            Tweak.ApplyTheme(target);
                        });
                        lastDark = target;
                        return target ? "Mode sombre" : "Mode clair";
                    }, cancel: false);
                }
            }
        };
    }

    private void Page(object sender, RoutedEventArgs e)
    {
        int num = int.Parse((string)((Button)sender).Tag);
        for (int i = 0; i < Sections.Children.Count; i++)
        {
            Sections.Children[i].Visibility = ((i != num) ? Visibility.Collapsed : Visibility.Visible);
        }
        Scroll.ScrollToTop();
        Result.Text = "";
    }

    private static void Check(Panel panel, object value, string label, bool selected = false)
    {
        CheckBox checkBox = new CheckBox
        {
            Tag = value,
            Content = label,
            IsChecked = selected,
            Margin = new Thickness(0.0, 6.0, 0.0, 6.0)
        };
        checkBox.SetResourceReference(Control.ForegroundProperty, "Text.Primary");
        panel.Children.Add(checkBox);
    }

    private static T[] Selected<T>(Panel panel)
    {
        return (from x in panel.Children.OfType<CheckBox>()
            where x.IsChecked == true
            select x.Tag).OfType<T>().ToArray();
    }

    private static void Require(bool ok, string msg = "Sélectionnez au moins un élément.")
    {
        if (!ok)
        {
            throw new InvalidOperationException(msg);
        }
    }

    private void Scan()
    {
        Tweak[] array = Selected<Tweak>(Options);
        Options.Children.Clear();
        Tweak[] all = Tweak.All;
        foreach (Tweak tweak in all)
        {
            Check(Options, tweak, tweak.Label + "  ·  " + tweak.State(), array.Contains(tweak));
        }
    }

    private void ChooseGroup(object s, SelectionChangedEventArgs e)
    {
        foreach (CheckBox child in Options.Children)
        {
            child.IsChecked = Group.SelectedIndex == 1 || ((Tweak)child.Tag).Group == Group.SelectedItem as string;
        }
    }

    private async Task Run(string title, string? ask, Func<CancellationToken, Task<string>> work, bool cancel = true)
    {
        Result.Text = title + "…";
        TextBlock result = Result;
        result.Text = await main.RunTool(title, ask, work, cancel);
    }

    private async Task<JsonElement[]> Script(string mode, CancellationToken token, string? value = null)
    {
        bool flag = ((mode == "Remove" || mode == "Brightness") ? true : false);
        bool flag2 = flag;
        if (mode == "Remove" && !ToolRules.OptionalApps.Contains(value))
        {
            throw new InvalidOperationException("Paquet non autorisé.");
        }
        List<string> list = new List<string> { "-Mode", mode };
        if (value != null)
        {
            list.AddRange(new string[2] { "-Value", value });
        }
        ScriptRunResult scriptRunResult = await main.Services.Runner.ToolContext(main.TaskTitle, token).RunScript("Tools.ps1", list, !flag2, null, TimeSpan.FromMinutes(2L), quiet: true);
        if (scriptRunResult.Result?.Status != "OK" || scriptRunResult.Outcome.ExitCode != 0)
        {
            throw new IOException(scriptRunResult.Result?.Text ?? "Windows n’a pas confirmé le résultat.");
        }
        return scriptRunResult.Json.Select((string j) => JsonSerializer.Deserialize<JsonElement>(j)).ToArray();
    }

    private async void Action(object sender, RoutedEventArgs e)
    {
        string op = (string)((Button)sender).Tag;
        try
        {
            if (op == "stop")
            {
                timer.Stop();
                TimerState.Text = "Programmation arrêtée.";
                return;
            }
            if (main.IsBusy)
            {
                Result.Text = "Attendez la fin de la tâche en cours.";
                return;
            }
            switch (op)
            {
            case "scan":
                Scan();
                Result.Text = "Valeurs du Registre actualisées.";
                break;
            case "undo":
            case "apply":
            {
                Tweak[] items = Selected<Tweak>(Options);
                Require(items.Length != 0);
                string text = ((op == "apply") ? "Appliquer les réglages" : "Restaurer les valeurs sauvegardées");
                await Run(text, text + " ?\n" + string.Join("\n", items.Select((Tweak x) => x.Label)), async (CancellationToken _) =>
                {
                    await Task.Run(() =>
                    {
                        Tweak[] array3 = items;
                        for (int i = 0; i < array3.Length; i++)
                        {
                            array3[i].Change(op == "undo");
                        }
                    });
                    return $"{items.Length} option(s) traitée(s). Une reconnexion peut être nécessaire.";
                }, cancel: false);
                Scan();
                break;
            }
            case "export":
            {
                string[] array2 = (from t in Selected<Tweak>(Options)
                    select t.Name).ToArray();
                Require(array2.Length != 0);
                SaveFileDialog saveFileDialog = new SaveFileDialog
                {
                    Filter = "Profil de réglages|*.json",
                    FileName = "Reglages-FH"
                };
                if (saveFileDialog.ShowDialog() == true)
                {
                    await File.WriteAllTextAsync(saveFileDialog.FileName, JsonSerializer.Serialize(array2));
                    Result.Text = "Profil enregistré.";
                }
                break;
            }
            case "import":
            {
                OpenFileDialog openFileDialog = new OpenFileDialog
                {
                    Filter = "Profil de réglages|*.json"
                };
                if (openFileDialog.ShowDialog() != true)
                {
                    break;
                }
                Require(new FileInfo(openFileDialog.FileName).Length < 64000, "Profil trop volumineux.");
                string[] array = JsonSerializer.Deserialize<string[]>(await File.ReadAllTextAsync(openFileDialog.FileName)) ?? Array.Empty<string>();
                Require(array.All((string id) => Tweak.All.Any((Tweak t) => t.Name == id)), "Profil inconnu.");
                Group.SelectedIndex = 0;
                foreach (CheckBox child in Options.Children)
                {
                    child.IsChecked = array.Contains(((Tweak)child.Tag).Name);
                }
                Result.Text = "Profil chargé. Vérifiez la sélection avant application.";
                break;
            }
            case "apps":
                await Run("Applications facultatives", null, async (CancellationToken token) =>
                {
                    Packages.Children.Clear();
                    JsonElement[] array3 = await Script("Inventory", token);
                    for (int i = 0; i < array3.Length; i++)
                    {
                        JsonElement jsonElement = array3[i];
                        string text2 = jsonElement.GetProperty("Name").GetString();
                        if (ToolRules.OptionalApps.Contains(text2))
                        {
                            Check(Packages, text2, text2 + " · " + jsonElement.GetProperty("Version").GetString());
                        }
                    }
                    return $"{Packages.Children.Count} paquet(s) facultatif(s) identifié(s).";
                });
                break;
            case "remove":
            {
                string[] apps = Selected<string>(Packages);
                Require(apps.Length != 0);
                await Run("Désinstallation par utilisateur", "La suppression peut effacer les données locales. Après sauvegarde, désinstaller pour le compte actif ?\n" + string.Join("\n", apps), async (CancellationToken token) =>
                {
                    string[] array3 = apps;
                    foreach (string app in array3)
                    {
                        await Script("Remove", token, app);
                        CheckBox element = Packages.Children.OfType<CheckBox>().First((CheckBox c) => (string)c.Tag == app);
                        Packages.Children.Remove(element);
                    }
                    return $"{apps.Length} paquet(s) désinstallé(s).";
                }, cancel: false);
                break;
            }
            case "close":
            case "process":
            case "startup":
            case "services":
                await ActivityAction(op);
                break;
            case "dark":
            case "light":
            case "reset":
            case "timer":
            case "level":
            case "screens":
                await DisplayAction(op);
                break;
            case "clean":
            case "savePrefs":
            case "cleanScan":
            case "loadPrefs":
            case "all":
                await Storage(op);
                break;
            case "readHosts":
                Domains.Text = string.Join("\n", ToolRules.ReadBlock(LocalFiles.ReadHosts()).Domains);
                Result.Text = "Liste AtelierPC relue dans le fichier hosts.";
                break;
            case "preset":
                Domains.Text = "doubleclick.net\nad.doubleclick.net\ngoogleads.g.doubleclick.net\npagead2.googlesyndication.com\nwww.googleadservices.com\nads.yahoo.com\nads.twitter.com\nadservice.google.com";
                Result.Text = "Exemple de huit domaines. Vérifiez la liste avant application.";
                break;
            case "hosts":
            case "unhosts":
            {
                string domains = ((op == "hosts") ? Domains.Text : null);
                int value = ((domains != null) ? ToolRules.Domains(domains).Length : 0);
                await Run("Filtrage local", (domains == null) ? "Retirer les entrées AtelierPC ?" : $"Remplacer la liste AtelierPC par {value} domaines sur tout le poste ?", async (CancellationToken _) =>
                {
                    await Task.Run(() =>
                    {
                        LocalFiles.UpdateHosts(domains);
                    });
                    Domains.Text = string.Join("\n", ToolRules.ReadBlock(LocalFiles.ReadHosts()).Domains);
                    return "Fichier hosts contrôlé. Les caches DNS peuvent retarder la prise en compte.";
                }, cancel: false);
                break;
            }
            default:
                await ImageAction(op);
                break;
            }
        }
        catch (Exception ex)
        {
            Result.Text = ex.Message;
        }
    }

    private static Dictionary<int, (string Name, double? Cpu, long Ram, DateTime? Started)> Snapshot()
    {
        Dictionary<int, (string, double?, long, DateTime?)> dictionary = new Dictionary<int, (string, double?, long, DateTime?)>();
        Process[] processes = Process.GetProcesses();
        foreach (Process process in processes)
        {
            using (process)
            {
                try
                {
                    DateTime? item = null;
                    double? item2 = null;
                    try
                    {
                        item = process.StartTime;
                        item2 = process.TotalProcessorTime.TotalSeconds;
                    }
                    catch (Exception)
                    {
                    }
                    dictionary[process.Id] = (process.ProcessName, item2, process.WorkingSet64, item);
                }
                catch (Exception)
                {
                }
            }
        }
        return dictionary;
    }

    private void Filter(object s, TextChangedEventArgs e)
    {
        if (Activity?.ItemsSource != null)
        {
            Activity.Items.Filter = (object x) => x.ToString()?.Contains(Search.Text, StringComparison.OrdinalIgnoreCase) ?? false;
        }
    }

    private async Task ActivityAction(string op)
    {
        if (op == "startup")
        {
            main.CurrentPageKey = "maintenance";
            return;
        }
        if (op == "close")
        {
            object selectedItem = Activity.SelectedItem;
            ProcessLine row = selectedItem as ProcessLine;
            if ((object)row == null || !row.Début.HasValue || row.PID == Environment.ProcessId)
            {
                throw new InvalidOperationException("Sélectionnez une application avec fenêtre.");
            }
            await Run("Fermeture", $"Demander la fermeture de {row.Nom} ({row.PID}) ? Enregistrez votre travail.", (CancellationToken _) =>
            {
                using Process process = Process.GetProcessById(row.PID);
                DateTime startTime = process.StartTime;
                DateTime? début = row.Début;
                Require(début.HasValue && startTime == début.GetValueOrDefault() && process.SessionId == Process.GetCurrentProcess().SessionId && process.MainWindowHandle != IntPtr.Zero && process.CloseMainWindow(), "Fermeture impossible.");
                return Task.FromResult("Demande de fermeture transmise.");
            }, cancel: false);
            return;
        }
        await Run((op == "process") ? "Mesure des processus" : "Services Windows", null, async (CancellationToken token) =>
        {
            Search.Clear();
            if (op == "services")
            {
                DataGrid activity = Activity;
                activity.ItemsSource = (await Script("Services", token)).Select((JsonElement x) => new ServiceLine(x.GetProperty("Name").ToString(), x.GetProperty("Display").ToString(), x.GetProperty("State").ToString(), x.GetProperty("Start").ToString())).ToList();
            }
            else
            {
                Dictionary<int, (string Name, double? Cpu, long Ram, DateTime? Started)> a = await Task.Run((Func<Dictionary<int, (string, double?, long, DateTime?)>>)Snapshot, token);
                Stopwatch clock = Stopwatch.StartNew();
                await Task.Delay(900, token);
                Dictionary<int, (string, double?, long, DateTime?)> source = await Task.Run((Func<Dictionary<int, (string, double?, long, DateTime?)>>)Snapshot, token);
                double capacity = clock.Elapsed.TotalSeconds * (double)Environment.ProcessorCount;
                Activity.ItemsSource = (from x in source.Select((KeyValuePair<int, (string Name, double? Cpu, long Ram, DateTime? Started)> x) =>
                    {
                        (string, double?, long, DateTime?) value = x.Value;
                        double? num;
                        if (a.TryGetValue(x.Key, out (string, double?, long, DateTime?) value2))
                        {
                            DateTime? item = value2.Item4;
                            DateTime? item2 = value.Item4;
                            if (item.HasValue == item2.HasValue && (!item.HasValue || item.GetValueOrDefault() == item2.GetValueOrDefault()) && value.Item2.HasValue && value2.Item2.HasValue)
                            {
                                num = Math.Round(Math.Clamp((value.Item2.Value - value2.Item2.Value) * 100.0 / capacity, 0.0, 100.0), 1);
                                goto IL_00d5;
                            }
                        }
                        num = null;
                        goto IL_00d5;
                        IL_00d5:
                        double? cPU = num;
                        return new ProcessLine(x.Key, value.Item1, cPU, Math.Round((double)value.Item3 / 1048576.0, 1), value.Item4);
                    })
                    orderby x.RAM_Mio descending
                    select x).ToArray();
            }
            return Activity.Items.Count + " entrées à " + DateTime.Now.ToString("HH:mm:ss");
        });
    }

    private void PickScreen(object sender, SelectionChangedEventArgs e)
    {
        if (Screens.SelectedItem is ScreenItem screenItem)
        {
            Level.Value = screenItem.Value;
        }
    }

    private async Task DisplayAction(string op)
    {
        if (op == "screens")
        {
            await Run("Détection des écrans", null, async (CancellationToken token) =>
            {
                List<ScreenItem> rows = new List<ScreenItem>();
                try
                {
                    JsonElement[] array = await Script("ReadBrightness", token);
                    if (array.Length != 0)
                    {
                        rows.Add(new ScreenItem("Écran(s) interne(s) · WMI", null, array[0].GetProperty("Level").GetInt32()));
                    }
                }
                catch (IOException)
                {
                }
                foreach (var (text, value2) in await Task.Run(() => ExternalMonitor.Scan(), token))
                {
                    rows.Add(new ScreenItem(text, text, value2));
                }
                Screens.ItemsSource = rows;
                Screens.SelectedIndex = 0;
                return (rows.Count == 0) ? "Aucun contrôle de luminosité disponible." : (rows.Count + " contrôle(s) de luminosité.");
            });
            return;
        }
        if (op == "level")
        {
            ScreenItem item = (Screens.SelectedItem as ScreenItem) ?? throw new InvalidOperationException("Détectez et sélectionnez un écran.");
            int value = (int)Level.Value;
            await Run("Luminosité", $"{item.Label} · régler à {value} % ?", async (CancellationToken token) =>
            {
                if (item.External != null)
                {
                    return "Luminosité relue · " + (await Task.Run(() => ExternalMonitor.Scan(item.External, value))).First(((string Name, int Value) x) => x.Name == item.External).Item2 + " %";
                }
                await Script("Brightness", token, value.ToString());
                return "Demande acceptée par WMI.";
            }, cancel: false);
            return;
        }
        TimeSpan day = TimeSpan.Zero;
        TimeSpan night = TimeSpan.Zero;
        if (op == "timer")
        {
            day = TimeSpan.ParseExact(Light.Text, "hh\\:mm", null);
            night = TimeSpan.ParseExact(Dark.Text, "hh\\:mm", null);
        }
        bool target = op == "dark" || (op == "timer" && ToolRules.Dark(DateTime.Now.TimeOfDay, day, night));
        await Run("Thème Windows", (op == "timer") ? "Appliquer et programmer le thème pendant cette session AtelierPC ?" : "Changer le thème Windows et arrêter la programmation ?", async (CancellationToken _) =>
        {
            timer.Stop();
            await Task.Run(() =>
            {
                Tweak.ApplyTheme(target, op == "reset");
            });
            lastDark = target;
            if (op == "timer")
            {
                light = day;
                dark = night;
                timer.Start();
            }
            TimerState.Text = (timer.IsEnabled ? $"Actif · clair {day:hh\\:mm} / sombre {night:hh\\:mm}" : "Programmation arrêtée.");
            return "Réglage du thème terminé.";
        }, cancel: false);
    }

    private async Task Storage(string op)
    {
        switch (op)
        {
        case "all":
            Files.SelectAll();
            return;
        case "cleanScan":
            Files.ItemsSource = null;
            await Run("Analyse des fichiers temporaires", null, async (CancellationToken token) =>
            {
                List<Candidate> list = await Task.Run(() =>
                {
                    List<Candidate> list2 = new List<Candidate>();
                    string[] array = new string[2]
                    {
                        Path.GetTempPath(),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrashDumps")
                    };
                    foreach (string path in array)
                    {
                        if (Directory.Exists(path) && !File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                        {
                            foreach (string item in Directory.EnumerateFiles(path))
                            {
                                token.ThrowIfCancellationRequested();
                                try
                                {
                                    if (ToolRules.Eligible(item, DateTime.UtcNow.AddDays(-7.0)))
                                    {
                                        FileInfo fileInfo = new FileInfo(item);
                                        list2.Add(new Candidate(item, fileInfo.Length, fileInfo.LastWriteTimeUtc));
                                        if (list2.Count >= 2000)
                                        {
                                            return list2;
                                        }
                                    }
                                }
                                catch (IOException)
                                {
                                }
                                catch (UnauthorizedAccessException)
                                {
                                }
                            }
                        }
                    }
                    return list2;
                });
                Files.ItemsSource = list;
                return $"{list.Count} fichier(s) · {(double)list.Sum((Candidate x) => x.Size) / 1048576.0:N1} Mio";
            });
            return;
        case "clean":
        {
            Candidate[] items = Files.SelectedItems.Cast<Candidate>().ToArray();
            Require(items.Length != 0);
            await Run("Nettoyage", $"Supprimer définitivement les {items.Length} fichiers sélectionnés ({(double)items.Sum((Candidate x) => x.Size) / 1048576.0:N1} Mio) ?", (CancellationToken token) => Task.Run(() =>
            {
                int num = 0;
                Candidate[] array = items;
                foreach (Candidate candidate in array)
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        if (candidate.Valid())
                        {
                            File.Delete(candidate.FilePath);
                            num++;
                        }
                    }
                    catch (IOException)
                    {
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }
                }
                if (num != items.Length)
                {
                    throw new IOException($"{num} supprimés, {items.Length - num} modifiés ou inaccessibles.");
                }
                return $"{num} fichier(s) supprimé(s).";
            }));
            Files.ItemsSource = null;
            return;
        }
        }
        string[] apps = Selected<string>(BackupItems);
        Require(apps.Length != 0);
        bool restore = op == "loadPrefs";
        OpenFolderDialog openFolderDialog = new OpenFolderDialog();
        if (openFolderDialog.ShowDialog() != true)
        {
            return;
        }
        string folder = (restore ? openFolderDialog.FolderName : Path.Combine(openFolderDialog.FolderName, "FH-" + Guid.NewGuid().ToString("N")));
        string text = (restore ? "Restaurer les préférences et remplacer les fichiers locaux depuis une sauvegarde de confiance" : "Sauvegarder les préférences");
        await Run(text, text + " ? Fermez les applications.\n" + string.Join(", ", apps) + "\n" + folder, (CancellationToken token) => Task.Run(() =>
        {
            int value = LocalFiles.Copy(folder, apps, restore, token);
            return $"{value} fichier(s) copié(s) · {folder}";
        }));
    }

    private static void Encode(BitmapSource img, string path, bool overwrite)
    {
        using FileStream stream = new FileStream(path, (!overwrite) ? FileMode.CreateNew : FileMode.Create, FileAccess.Write);
        PngBitmapEncoder pngBitmapEncoder = new PngBitmapEncoder();
        pngBitmapEncoder.Frames.Add(BitmapFrame.Create(img));
        pngBitmapEncoder.Save(stream);
    }

    private async Task ImageAction(string op)
    {
        switch (op)
        {
        case "clear":
            Picture.Source = null;
            ContentText.Clear();
            Result.Text = "";
            return;
        case "copy":
            Clipboard.SetText(ContentText.Text);
            return;
        case "qr":
        {
            string text = ContentText.Text;
            Require(text.Length > 0, "Saisissez du texte.");
            PixelData pixelData = new BarcodeWriterPixelData
            {
                Format = BarcodeFormat.QR_CODE,
                Options = new QrCodeEncodingOptions
                {
                    CharacterSet = "UTF-8",
                    Width = 512,
                    Height = 512,
                    Margin = 4
                }
            }.Write(text);
            Picture.Source = BitmapSource.Create(pixelData.Width, pixelData.Height, 96.0, 96.0, PixelFormats.Bgra32, null, pixelData.Pixels, pixelData.Width * 4);
            return;
        }
        case "open":
        case "paste":
        {
            BitmapSource bitmapSource;
            if (op == "paste")
            {
                bitmapSource = Clipboard.GetImage();
            }
            else
            {
                OpenFileDialog openFileDialog = new OpenFileDialog
                {
                    Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp"
                };
                if (openFileDialog.ShowDialog() != true)
                {
                    return;
                }
                using FileStream bitmapStream = File.OpenRead(openFileDialog.FileName);
                bitmapSource = BitmapFrame.Create(bitmapStream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            }
            Require(bitmapSource != null && (long)bitmapSource.PixelWidth * (long)bitmapSource.PixelHeight <= 20000000, "Image absente ou supérieure à 20 mégapixels.");
            Picture.Source = bitmapSource;
            ContentText.Clear();
            return;
        }
        }
        BitmapSource img = (Picture.Source as BitmapSource) ?? throw new InvalidOperationException("Choisissez une image.");
        if (op == "png")
        {
            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                Filter = "Image PNG|*.png",
                FileName = "Image-FH"
            };
            if (saveFileDialog.ShowDialog() == true)
            {
                Encode(img, saveFileDialog.FileName, overwrite: true);
            }
            return;
        }
        if (op == "decode")
        {
            FormatConvertedBitmap formatConvertedBitmap = new FormatConvertedBitmap(img, PixelFormats.Bgra32, null, 0.0);
            int w = formatConvertedBitmap.PixelWidth;
            int h = formatConvertedBitmap.PixelHeight;
            byte[] bytes = new byte[w * h * 4];
            formatConvertedBitmap.CopyPixels(bytes, w * 4, 0);
            ContentText.Clear();
            await Run("Lecture du code", null, async (CancellationToken _) =>
            {
                Result result = await Task.Run(() => new BarcodeReaderGeneric
                {
                    AutoRotate = true
                }.Decode(bytes, w, h, RGBLuminanceSource.BitmapFormat.BGRA32));
                ContentText.Text = result?.Text ?? "";
                return (result == null) ? "Aucun code reconnu." : ("Code lu · " + result.BarcodeFormat);
            }, cancel: false);
            return;
        }
        if (op != "ocr")
        {
            return;
        }
        ContentText.Clear();
        await Run("Reconnaissance de texte", null, async (CancellationToken token) =>
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString() + ".png");
            Encode(img, path, overwrite: false);
            try
            {
                JsonElement[] array = await Script("Ocr", token, path);
                ContentText.Text = string.Join(Environment.NewLine, array.Select((JsonElement r) => r.GetProperty("Text").GetString()));
                return $"{array.Length} ligne(s) reconnue(s).";
            }
            finally
            {
                File.Delete(path);
            }
        });
    }
}
