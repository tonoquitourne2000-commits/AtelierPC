using System.Windows;
using System.Windows.Controls;
using AtelierPC.Core.Reports;
using AtelierPC.Services;

namespace AtelierPC.Dialogs;

/// <summary>Liste de points de contrôle (ex. compatibilité Windows 11), avec leur état et un conseil.</summary>
public partial class ChecksDialog : Window
{
    public ChecksDialog(string title, string summary, IEnumerable<CheckItem> checks)
    {
        InitializeComponent();
        ThemeService.Attach(this);
        Title = title;
        Heading.Text = title;
        Summary.Text = summary;
        foreach (var c in checks) CheckList.Items.Add(BuildRow(c));
    }

    private UIElement BuildRow(CheckItem c)
    {
        var (bg, fg) = c.Status switch
        {
            CheckStatus.Ok => ("Status.Ok.Bg", "Status.Ok"),
            CheckStatus.Attention => ("Status.Warn.Bg", "Status.Warn"),
            CheckStatus.Probleme => ("Status.Error.Bg", "Status.Error"),
            _ => ("Badge.Mod.Bg", "Badge.Mod.Fg"),
        };
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var pill = new Border
        {
            Style = (Style)FindResource("Badge"),
            Margin = new Thickness(0, 1, 12, 0),
            VerticalAlignment = VerticalAlignment.Top,
            MinWidth = 78,
            Child = new TextBlock { Text = c.StatusLabel, FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center },
        };
        pill.SetResourceReference(Border.BackgroundProperty, bg);
        ((TextBlock)pill.Child).SetResourceReference(TextBlock.ForegroundProperty, fg);
        DockPanel.SetDock(pill, Dock.Left);
        row.Children.Add(pill);

        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = c.Title, Style = (Style)FindResource("Text.H3") });
        if (!string.IsNullOrWhiteSpace(c.Detail))
            text.Children.Add(new TextBlock { Text = c.Detail, Style = (Style)FindResource("Text.Muted"), Margin = new Thickness(0, 2, 0, 0) });
        if (!string.IsNullOrWhiteSpace(c.Advice))
        {
            var advice = new TextBlock { Text = c.Advice, Style = (Style)FindResource("Text.Body"), FontSize = 13, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap };
            advice.SetResourceReference(TextBlock.ForegroundProperty, "Link");
            text.Children.Add(advice);
        }
        row.Children.Add(text);
        return row;
    }
}
