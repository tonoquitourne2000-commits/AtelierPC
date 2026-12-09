using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AtelierPC.Core.Info;
using AtelierPC.Services;

namespace AtelierPC.Dialogs;

/// <summary>Affichage de clés (BitLocker, clé Windows du BIOS), à l'écran uniquement.</summary>
public partial class SecretsDialog : Window
{
    private readonly List<string> _copied = new();

    public SecretsDialog(IReadOnlyList<RecoveryKeyInfo> keys, string? title = null)
    {
        InitializeComponent();
        if (title is not null)
        {
            Title = title;
            Heading.Text = title;
        }
        ThemeService.Attach(this);
        foreach (var k in keys) KeyList.Items.Add(BuildRow(k));
        Closed += (_, _) => ClearClipboardIfOurs();
    }

    private UIElement BuildRow(RecoveryKeyInfo k)
    {
        var card = new Border { Style = (Style)FindResource("Card"), Margin = new Thickness(0, 0, 0, 10) };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var info = new StackPanel();
        info.Children.Add(new TextBlock
        {
            Text = k.MountPoint?.EndsWith(':') == true
                ? $"Lecteur {k.MountPoint}   ·   identifiant {k.KeyProtectorId}"
                : $"{k.MountPoint}   ·   {k.KeyProtectorId}",
            Style = (Style)FindResource("Text.Muted"),
        });
        info.Children.Add(new TextBlock
        {
            Text = k.RecoveryPassword,
            FontFamily = (FontFamily)FindResource("Font.Mono"),
            FontSize = 17,
            Margin = new Thickness(0, 6, 0, 0),
            TextWrapping = TextWrapping.Wrap,
        });
        Grid.SetColumn(info, 0);
        grid.Children.Add(info);

        var copy = new Button { Content = "Copier", Style = (Style)FindResource("Btn.Secondary"), Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        copy.Click += (_, _) =>
        {
            try
            {
                Clipboard.SetText(k.RecoveryPassword ?? string.Empty);
                _copied.Add(k.RecoveryPassword ?? string.Empty);
                copy.Content = "Copiée";
            }
            catch (System.Runtime.InteropServices.COMException) { copy.Content = "Réessayer"; }
        };
        Grid.SetColumn(copy, 1);
        grid.Children.Add(copy);
        card.Child = grid;
        return card;
    }

    private void ClearClipboardIfOurs()
    {
        try
        {
            if (Clipboard.ContainsText() && _copied.Contains(Clipboard.GetText())) Clipboard.Clear();
        }
        catch (System.Runtime.InteropServices.COMException) { }
    }

}
