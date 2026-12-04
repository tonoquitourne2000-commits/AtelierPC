using System.IO;
using System.Windows;
using System.Windows.Controls;
using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;
using AtelierPC.Services;

namespace AtelierPC.Dialogs;

/// <summary>Choix de l'édition Office et saisie masquée de la clé.</summary>
public partial class OfficeDialog : Window
{
    private readonly List<RadioButton> _choices = new();
    private readonly string _setupPath;
    private bool _syncing;

    /// <summary>Demande validée (null si annulé). La clé n'est conservée nulle part ailleurs.</summary>
    public OfficeRequest? Request { get; private set; }

    public OfficeDialog(OfficeSettings office, string setupPath)
    {
        InitializeComponent();
        ThemeService.Attach(this);
        _setupPath = setupPath;

        for (int i = 0; i < office.Products.Count; i++)
        {
            var rb = new RadioButton
            {
                Style = (Style)FindResource("Option.Card"),
                GroupName = "office",
                Content = new TextBlock { Text = office.Products[i].Label, TextWrapping = TextWrapping.Wrap },
                IsChecked = i == 0,
                Tag = i,
            };
            _choices.Add(rb);
            ProductList.Items.Add(rb);
        }
        if (_choices.Count == 0)
        {
            ProductList.Items.Add(new TextBlock { Text = "Aucune édition configurée dans config\\settings.json.", Style = (Style)FindResource("Text.Secondary") });
            LaunchButton.IsEnabled = false;
        }
        UpdateOdtWarning();
        Loaded += (_, _) => KeyBox.Focus();
        Closed += (_, _) => ClearKey();
    }

    private void UpdateOdtWarning()
    {
        bool missing = ActivateOnly.IsChecked != true && !File.Exists(_setupPath);
        OdtWarning.Visibility = missing ? Visibility.Visible : Visibility.Collapsed;
        OdtWarningText.Text = $"Office Deployment Tool introuvable. Téléchargez-le sur le site de Microsoft et copiez setup.exe dans :\n{_setupPath}";
    }

    private void OnActivateOnlyChanged(object sender, RoutedEventArgs e) => UpdateOdtWarning();

    private void OnShowKeyChanged(object sender, RoutedEventArgs e)
    {
        _syncing = true;
        if (ShowKey.IsChecked == true)
        {
            KeyText.Text = KeyBox.Password;
            KeyText.Visibility = Visibility.Visible;
            KeyBox.Visibility = Visibility.Collapsed;
            KeyText.Focus();
            KeyText.CaretIndex = KeyText.Text.Length;
        }
        else
        {
            KeyBox.Password = KeyText.Text;
            KeyText.Text = string.Empty;
            KeyBox.Visibility = Visibility.Visible;
            KeyText.Visibility = Visibility.Collapsed;
            KeyBox.Focus();
        }
        _syncing = false;
    }

    private void OnKeyChanged(object sender, RoutedEventArgs e)
    {
        if (!_syncing) ErrorText.Visibility = Visibility.Collapsed;
    }

    private void OnKeyTextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_syncing) ErrorText.Visibility = Visibility.Collapsed;
    }

    private string CurrentKey() => ShowKey.IsChecked == true ? KeyText.Text : KeyBox.Password;

    private void OnLaunch(object sender, RoutedEventArgs e)
    {
        var key = OfficeRequest.NormalizeKey(CurrentKey());
        if (key is null)
        {
            ErrorText.Text = "Format invalide : 25 lettres ou chiffres attendus (les tirets sont facultatifs).";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
        if (ActivateOnly.IsChecked != true && !File.Exists(_setupPath))
        {
            ErrorText.Text = "Impossible d'installer Office sans setup.exe (voir l'avertissement ci-dessus), ou cochez « activer seulement ».";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
        var index = _choices.FindIndex(c => c.IsChecked == true);
        Request = new OfficeRequest { ProductIndex = Math.Max(0, index), ActivateOnly = ActivateOnly.IsChecked == true, Key = key };
        DialogResult = true;
    }

    private void ClearKey()
    {
        KeyBox.Clear();
        KeyText.Clear();
    }
}
