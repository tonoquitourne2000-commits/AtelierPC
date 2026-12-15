using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AtelierPC.Core.Config;

namespace AtelierPC.Services;

/// <summary>
/// Contrôle visuel des thèmes, lancé par la compilation automatique (« AtelierPC.exe --controle-theme dossier ») :
/// dessine les contrôles de saisie et de sélection dans les thèmes sombre et clair, en images PNG.
/// </summary>
public static class ThemeSelfTest
{
    public static int Run(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            foreach (var theme in new[] { ThemeChoice.Sombre, ThemeChoice.Clair })
            {
                ThemeService.Apply(theme);
                var root = Sample();
                root.Measure(new Size(900, 760));
                root.Arrange(new Rect(0, 0, 900, 760));
                root.UpdateLayout();
                var bmp = new RenderTargetBitmap(900, 760, 96, 96, PixelFormats.Pbgra32);
                bmp.Render(root);
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(bmp));
                using var f = File.Create(Path.Combine(folder, $"theme_{theme}.png"));
                png.Save(f);
            }
            return 0;
        }
        catch (Exception ex)
        {
            try { File.WriteAllText(Path.Combine(folder, "ERREUR.txt"), ex.ToString()); } catch (IOException) { }
            return 1;
        }
    }

    private static FrameworkElement Sample()
    {
        var panel = new StackPanel { Margin = new Thickness(24) };
        Title(panel, "Zone de texte, listes déroulantes et cases");
        panel.Children.Add(new TextBox { Text = "Texte saisi", Width = 300, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) });
        var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        var combo = new ComboBox { Width = 240, Margin = new Thickness(0, 0, 12, 0), ItemsSource = new[] { "20 minutes (standard)", "1 heure" }, SelectedIndex = 0 };
        var editable = new ComboBox { Width = 160, IsEditable = true, Text = "50 %", ItemsSource = new[] { "25 %", "50 %" } };
        row.Children.Add(combo);
        row.Children.Add(editable);
        panel.Children.Add(row);
        var checks = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        checks.Children.Add(new CheckBox { Content = "Cochée", IsChecked = true, Margin = new Thickness(0, 0, 16, 0) });
        checks.Children.Add(new CheckBox { Content = "Non cochée" });
        panel.Children.Add(checks);
        panel.Children.Add(new Slider { Width = 240, Minimum = 0, Maximum = 100, Value = 70, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) });
        panel.Children.Add(new ProgressBar { Value = 40, Width = 300, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 12) });
        Title(panel, "Liste");
        var list = new ListBox { Height = 90, Width = 400, HorizontalAlignment = HorizontalAlignment.Left, ItemsSource = new[] { "Élément 1", "Élément sélectionné", "Élément 3" }, SelectedIndex = 1, Margin = new Thickness(0, 0, 0, 12) };
        panel.Children.Add(list);
        Title(panel, "Section dépliable");
        panel.Children.Add(new Expander { Header = "Préparation personnalisée", IsExpanded = true, Content = new TextBlock { Text = "Contenu de la section.", Margin = new Thickness(0, 6, 0, 0) }, Margin = new Thickness(0, 0, 0, 12) });
        Title(panel, "Tableau");
        panel.Children.Add(new DataGrid
        {
            Height = 120, Width = 500, HorizontalAlignment = HorizontalAlignment.Left, IsReadOnly = true, AutoGenerateColumns = true,
            ItemsSource = new[] { new { Nom = "explorer.exe", Processeur = "1 %" }, new { Nom = "AtelierPC.exe", Processeur = "3 %" } },
        });
        var buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        foreach (var s in new[] { "Btn.Primary", "Btn.Secondary", "Btn.Ghost" })
            buttons.Children.Add(new Button { Content = s, Style = (Style)Application.Current.FindResource(s), Margin = new Thickness(0, 0, 8, 0) });
        panel.Children.Add(buttons);
        var border = new Border { Child = panel };
        border.SetResourceReference(Border.BackgroundProperty, "Bg.Window");
        foreach (var tb in Find<TextBlock>(panel)) tb.SetResourceReference(TextBlock.ForegroundProperty, "Text.Primary");
        return border;
    }

    private static void Title(Panel p, string text)
    {
        var t = new TextBlock { Text = text, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 6) };
        p.Children.Add(t);
    }

    private static IEnumerable<T> Find<T>(Panel p) => p.Children.OfType<T>();
}
