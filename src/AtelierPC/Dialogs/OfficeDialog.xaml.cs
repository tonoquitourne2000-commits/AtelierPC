using System.IO;
using System.Windows;
using System.Windows.Controls;
using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;
using AtelierPC.Services;

namespace AtelierPC.Dialogs;

/// <summary>Choix de l'édition Office ; saisie masquée de la clé uniquement pour les éditions qui en demandent une.</summary>
public partial class OfficeDialog : Window
{
    private readonly List<RadioButton> _choices = new();
    private readonly OfficeSettings _office;
    private readonly string _setupPath;
    private bool _syncing;

    /// <summary>Demande validée (null si annulé). La clé n'est conservée nulle part ailleurs.</summary>
    public OfficeRequest? Request { get; private set; }

    public OfficeDialog(OfficeSettings office, string setupPath)
    {
        InitializeComponent();
        ThemeService.Attach(this);
        _setupPath = setupPath;
        _office = office;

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
            rb.Checked += (_, _) => UpdateKeyPanel();
            _choices.Add(rb);
            ProductList.Items.Add(rb);
        }
        if (_choices.Count == 0)
        {
            ProductList.Items.Add(new TextBlock { Text = "Aucune édition configurée dans config\\settings.json.", Style = (Style)FindResource("Text.Muted") });
            LaunchButton.IsEnabled = false;
        }
        UpdateOdtWarning();
        UpdateKeyPanel();
        Loaded += (_, _) => { if (KeyPanel.Visibility == Visibility.Visible) KeyBox.Focus(); };
        Closed += (_, _) => ClearKey();
    }

    private void UpdateOdtWarning()
    {
        bool missing = ActivateOnly.IsChecked != true && !File.Exists(_setupPath);
        OdtWarning.Visibility = missing ? Visibility.Visible : Visibility.Collapsed;
        OdtWarningText.Text = $"Office Deployment Tool introuvable. Téléchargez-le sur le site de Microsoft et copiez setup.exe dans :\n{_setupPath}";
    }

    private OfficeProduct? Selected
    {
        get
        {
            var i = _choices.FindIndex(c => c.IsChecked == true);
            return i >= 0 && i < _office.Products.Count ? _office.Products[i] : null;
        }
    }

    /// <summary>Clé : obligatoire pour les licences en volume, facultative sinon (activation seule).</summary>
    private void UpdateKeyPanel()
    {
        var p = Selected;
        bool activateOnly = ActivateOnly.IsChecked == true;
        bool keyNeeded = p?.KeyNeeded == true;
        KeyPanel.Visibility = keyNeeded || activateOnly ? Visibility.Visible : Visibility.Collapsed;
        KeyCaption.Text = keyNeeded ? "CLÉ DE LICENCE (25 CARACTÈRES)" : "CLÉ DE PRODUIT (25 CARACTÈRES), POUR UNE ACTIVATION PAR CLÉ";
        AccountInfo.Visibility = keyNeeded ? Visibility.Collapsed : Visibility.Visible;
        AccountInfoText.Text = p?.IsSubscription == true
            ? "Aucune clé à saisir : après l'installation, ouvrez Word et connectez-vous avec le compte Microsoft qui porte l'abonnement du client."
            : "Aucune clé à saisir : après l'installation, ouvrez Word et connectez-vous avec le compte Microsoft du client (ou saisissez la clé de la carte d'achat quand Word la demande).";
        ErrorText.Visibility = Visibility.Collapsed;
    }

    private void OnActivateOnlyChanged(object sender, RoutedEventArgs e)
    {
        UpdateOdtWarning();
        if (_office is not null) UpdateKeyPanel();
    }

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
        var product = Selected;
        bool activateOnly = ActivateOnly.IsChecked == true;
        bool keyRequired = product?.KeyNeeded == true || activateOnly;
        var raw = KeyPanel.Visibility == Visibility.Visible ? CurrentKey() : string.Empty;
        string? key = null;
        if (!string.IsNullOrWhiteSpace(raw) || keyRequired)
        {
            key = OfficeRequest.NormalizeKey(raw);
            if (key is null)
            {
                ErrorText.Text = string.IsNullOrWhiteSpace(raw)
                    ? "Cette édition demande une clé de licence."
                    : "Format invalide : 25 lettres ou chiffres attendus (les tirets sont facultatifs).";
                ErrorText.Visibility = Visibility.Visible;
                return;
            }
        }
        if (ActivateOnly.IsChecked != true && !File.Exists(_setupPath))
        {
            ErrorText.Text = "Impossible d'installer Office sans setup.exe (voir l'avertissement ci-dessus), ou cochez « activer seulement ».";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
        var index = _choices.FindIndex(c => c.IsChecked == true);
        Request = new OfficeRequest { ProductIndex = Math.Max(0, index), ActivateOnly = activateOnly, Key = key };
        DialogResult = true;
    }

    private void ClearKey()
    {
        KeyBox.Clear();
        KeyText.Clear();
    }
}
