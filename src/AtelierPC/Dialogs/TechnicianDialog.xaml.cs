using System.Windows;
using System.Windows.Controls;
using AtelierPC.Core.Config;
using AtelierPC.Services;

namespace AtelierPC.Dialogs;

/// <summary>Choix du technicien (au premier lancement, ou pour changer de technicien).</summary>
public partial class TechnicianDialog : Window
{
    private readonly List<RadioButton> _choices = new();

    public string? SelectedName { get; private set; }

    public TechnicianDialog(IReadOnlyList<string> technicians, string? current, bool allowCancel)
    {
        InitializeComponent();
        ThemeService.Attach(this);
        if (!allowCancel) CancelButton.Content = "Quitter";

        foreach (var name in technicians)
        {
            var rb = new RadioButton
            {
                Style = (Style)FindResource("Option.Card"),
                GroupName = "tech",
                Content = name,
                IsChecked = string.Equals(name, current, StringComparison.OrdinalIgnoreCase),
            };
            rb.Checked += (_, _) => NewName.Text = string.Empty;
            _choices.Add(rb);
            ExistingList.Items.Add(rb);
        }
        if (_choices.Count > 0 && !_choices.Any(c => c.IsChecked == true)) _choices[0].IsChecked = true;
        NewName.TextChanged += (_, _) =>
        {
            ErrorText.Visibility = Visibility.Collapsed;
            if (NewName.Text.Length > 0) foreach (var c in _choices) c.IsChecked = false;
        };
        Loaded += (_, _) => { if (_choices.Count == 0) NewName.Focus(); };
    }

    private void OnContinue(object sender, RoutedEventArgs e)
    {
        var typed = Preferences.CleanName(NewName.Text);
        var chosen = typed.Length > 0 ? typed : _choices.FirstOrDefault(c => c.IsChecked == true)?.Content as string;
        if (string.IsNullOrWhiteSpace(chosen))
        {
            ErrorText.Text = "Saisissez votre nom ou choisissez-le dans la liste.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
        SelectedName = chosen;
        DialogResult = true;
    }
}
