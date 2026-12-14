using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using AtelierPC.Core.Execution;
using AtelierPC.ViewModels;
using Microsoft.Win32;

namespace AtelierPC.Views;

public partial class WorkshopView : UserControl, IComponentConnector
{
    public record Rule(string Program, string Medium)
    {
        public string Label
        {
            get
            {
                string fileName = Path.GetFileName(Program);
                string medium = Medium;
                string text;
                if (medium == "Wired")
                {
                    text = "Ethernet";
                }
                else
                {
                    text = ((!(medium == "Wireless")) ? "Toutes" : "Wi-Fi");
                }
                return fileName + " · " + text;
            }
        }
    }

    private readonly (string Name, string V4, string V6)[] providers = new (string, string, string)[6]
    {
        ("Personnalisé", "", ""),
        ("Cloudflare", "1.1.1.1, 1.0.0.1", "2606:4700:4700::1111, 2606:4700:4700::1001"),
        ("Google", "8.8.8.8, 8.8.4.4", "2001:4860:4860::8888, 2001:4860:4860::8844"),
        ("Quad9", "9.9.9.9, 149.112.112.112", "2620:fe::fe, 2620:fe::9"),
        ("AdGuard", "94.140.14.14, 94.140.15.15", "2a10:50c0::ad1:ff, 2a10:50c0::ad2:ff"),
        ("Cloudflare Famille", "1.1.1.3, 1.0.0.3", "2606:4700:4700::1113, 2606:4700:4700::1003")
    };

    private string program = "";

    private static readonly string[] Media = new string[3] { "Any", "Wireless", "Wired" };

    private MainViewModel Main => ((ActionsPageViewModel)DataContext).Main;

    private string IP
    {
        get
        {
            if (Family.SelectedIndex != 1)
            {
                return "IPv4";
            }
            return "IPv6";
        }
    }

    public WorkshopView()
    {
        InitializeComponent();
        Family.ItemsSource = new string[2] { "IPv4", "IPv6" };
        Family.SelectedIndex = 0;
        Preset.ItemsSource = providers.Select(((string Name, string V4, string V6) x) => x.Name);
        Preset.SelectedIndex = 0;
        Days.ItemsSource = from i in Enumerable.Range(1, 5)
            select i * 7 + " jours";
        Days.SelectedIndex = 0;
    }

    private void Ready(object sender, RoutedEventArgs e)
    {
        if (!(DataContext is ActionsPageViewModel { DesktopPage: not false }))
        {
            return;
        }
        try
        {
            string id = (Adapters.SelectedItem as NetworkInterface)?.Id;
            NetworkInterface[] array = (from n in NetworkInterface.GetAllNetworkInterfaces()
                where n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                orderby n.OperationalStatus == OperationalStatus.Up descending
                select n).ToArray();
            Adapters.ItemsSource = array;
            Adapters.SelectedItem = array.FirstOrDefault((NetworkInterface x) => x.Id == id) ?? array.FirstOrDefault();
            Status(sender, e);
        }
        catch (Exception ex)
        {
            DnsStatus.Text = ex.Message;
        }
    }

    private void ShowDns(object sender, SelectionChangedEventArgs e)
    {
        if (sender == Family)
        {
            Populate(sender, e);
        }
        try
        {
            if (!(Adapters.SelectedItem is NetworkInterface networkInterface))
            {
                DnsStatus.Text = "Aucune carte sélectionnée.";
                return;
            }
            AddressFamily af = ((IP == "IPv4") ? AddressFamily.InterNetwork : AddressFamily.InterNetworkV6);
            IEnumerable<string> source = from a in networkInterface.GetIPProperties().DnsAddresses
                where a.AddressFamily == af
                select a.ToString();
            DnsStatus.Text = networkInterface.Description + " · DNS actuels · " + string.Join(", ", source.DefaultIfEmpty("Non disponible"));
        }
        catch (Exception ex)
        {
            DnsStatus.Text = ex.Message;
        }
    }

    private void Populate(object sender, SelectionChangedEventArgs e)
    {
        if (Preset.SelectedIndex >= 0)
        {
            (string, string, string) tuple = providers[Preset.SelectedIndex];
            Servers.Text = ((IP == "IPv4") ? tuple.Item2 : tuple.Item3);
        }
    }

    private async void RefreshRules(object sender, RoutedEventArgs e)
    {
        try
        {
            RuleStatus.Text = "Lecture du pare-feu…";
            ScriptRunResult scriptRunResult = await Main.Services.Runner.CreateReadContext("Pare-feu").RunScript("Workshop.ps1", new string[2] { "-Operation", "Rules" }, readOnly: true, null, TimeSpan.FromSeconds(30L));
            if (scriptRunResult.Result?.Status != "OK")
            {
                throw new IOException(scriptRunResult.Result?.Text ?? "Pare-feu non disponible.");
            }
            Rule[] array = scriptRunResult.Json.Select((string j) => JsonSerializer.Deserialize<Rule>(j)).OfType<Rule>().ToArray();
            Rules.ItemsSource = array;
            RuleStatus.Text = $"{array.Length} règle(s) AtelierPC enregistrée(s).";
        }
        catch (Exception ex)
        {
            RuleStatus.Text = ex.Message;
        }
    }

    private void PickRule(object sender, SelectionChangedEventArgs e)
    {
        if (Rules.SelectedItem is Rule rule)
        {
            string text = (FileLabel.Text = rule.Program);
            program = text;
            Medium.SelectedIndex = Array.IndexOf(Media, rule.Medium);
        }
    }

    private void Browse(object sender, RoutedEventArgs e)
    {
        OpenFileDialog openFileDialog = new OpenFileDialog
        {
            Filter = "Applications Windows|*.exe"
        };
        if (openFileDialog.ShowDialog() == true)
        {
            Rules.SelectedIndex = -1;
            string text = (FileLabel.Text = openFileDialog.FileName);
            program = text;
        }
    }

    private void Status(object sender, RoutedEventArgs e)
    {
        try
        {
            using RegistryKey registryKey = Registry.LocalMachine.OpenSubKey("SOFTWARE\\Microsoft\\WindowsUpdate\\UX\\Settings");
            string input = registryKey?.GetValue("PauseUpdatesExpiryTime") as string;
            PauseStatus.Text = ((DateTimeOffset.TryParse(input, out var result) && result > DateTimeOffset.Now) ? $"Pause enregistrée jusqu’au {result.LocalDateTime:dd/MM/yyyy HH:mm}. Vérifiez la prise en compte dans Windows Update." : "Aucune pause future détectée dans les réglages Windows.");
            int num = 0;
            (string, string, int)[] array = new (string, string, int)[4]
            {
                ("DataCollection", "DoNotShowFeedbackNotifications", 1),
                ("AdvertisingInfo", "DisabledByGroupPolicy", 1),
                ("System", "PublishUserActivities", 0),
                ("System", "UploadUserActivities", 0)
            };
            for (int i = 0; i < array.Length; i++)
            {
                var (text, name, num2) = array[i];
                using RegistryKey registryKey2 = Registry.LocalMachine.OpenSubKey("SOFTWARE\\Policies\\Microsoft\\Windows\\" + text);
                if (object.Equals(registryKey2?.GetValue(name), num2))
                {
                    num++;
                }
            }
            PrivacyStatus.Text = $"{num}/4 réglages renforcés · " + (Main.Personalization.Cards.FirstOrDefault((ActionCardViewModel c) => c.Definition.Id == "diagnostic-windows-minimum")?.State ?? "Voir la carte Télémétrie Windows");
        }
        catch (Exception ex)
        {
            PauseStatus.Text = ex.Message;
        }
    }

    private async void Telemetry(object sender, RoutedEventArgs e)
    {
        await Main.RunActionAsync(Main.Card("diagnostic-windows-minimum"), ((Button)sender).Tag as string == "undo", null);
        Status(sender, e);
    }

    private async void Execute(object sender, RoutedEventArgs e)
    {
        try
        {
            string op = (string)((Button)sender).Tag;
            WorkshopRequest workshopRequest = new WorkshopRequest(op, program, Media[Math.Max(0, Medium.SelectedIndex)], (Adapters.SelectedItem as NetworkInterface)?.Id ?? "", IP, (op == "Dns") ? Servers.Text.Trim() : "", 7 * (Days.SelectedIndex + 1));
            workshopRequest.Arguments();
            await Main.RunActionAsync(Main.Card("atelier-" + op.ToLowerInvariant()), undo: false, new ActionInputs
            {
                Workshop = workshopRequest
            });
            string text = op;
            if ((text == "Allow" || text == "Block") ? true : false)
            {
                RefreshRules(sender, e);
            }
            Ready(sender, e);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "AtelierPC");
        }
    }
}
