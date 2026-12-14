using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using AtelierPC.Core.Reports;
using AtelierPC.Services;

namespace AtelierPC.Dialogs;

public partial class ChecksDialog : Window, IComponentConnector
{
	public ChecksDialog(string title, string summary, IEnumerable<CheckItem> checks)
	{
		InitializeComponent();
		ThemeService.Attach(this);
		Title = title;
		Heading.Text = title;
		Summary.Text = summary;
		foreach (CheckItem check in checks)
		{
			CheckList.Items.Add(BuildRow(check));
		}
	}

	private UIElement BuildRow(CheckItem c)
	{
		(string, string) tuple = c.Status switch
		{
			CheckStatus.Ok => ("Status.Ok.Bg", "Status.Ok"), 
			CheckStatus.Attention => ("Status.Warn.Bg", "Status.Warn"), 
			CheckStatus.Probleme => ("Status.Error.Bg", "Status.Error"), 
			_ => ("Badge.Mod.Bg", "Badge.Mod.Fg"), 
		};
		string item = tuple.Item1;
		string item2 = tuple.Item2;
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 10.0)
		};
		Border border = new Border
		{
			Style = (Style)FindResource("Badge"),
			Margin = new Thickness(0.0, 1.0, 12.0, 0.0),
			VerticalAlignment = VerticalAlignment.Top,
			MinWidth = 78.0,
			Child = new TextBlock
			{
				Text = c.StatusLabel,
				FontSize = 11.5,
				FontWeight = FontWeights.SemiBold,
				HorizontalAlignment = HorizontalAlignment.Center
			}
		};
		border.SetResourceReference(Border.BackgroundProperty, item);
		((TextBlock)border.Child).SetResourceReference(TextBlock.ForegroundProperty, item2);
		DockPanel.SetDock(border, Dock.Left);
		dockPanel.Children.Add(border);
		StackPanel stackPanel = new StackPanel
		{
			Children = { (UIElement)new TextBlock
			{
				Text = c.Title,
				Style = (Style)FindResource("Text.H3")
			} }
		};
		if (!string.IsNullOrWhiteSpace(c.Detail))
		{
			stackPanel.Children.Add(new TextBlock
			{
				Text = c.Detail,
				Style = (Style)FindResource("Text.Muted"),
				Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
			});
		}
		if (!string.IsNullOrWhiteSpace(c.Advice))
		{
			TextBlock textBlock = new TextBlock
			{
				Text = c.Advice,
				Style = (Style)FindResource("Text.Body"),
				FontSize = 13.0,
				Margin = new Thickness(0.0, 3.0, 0.0, 0.0),
				TextWrapping = TextWrapping.Wrap
			};
			textBlock.SetResourceReference(TextBlock.ForegroundProperty, "Link");
			stackPanel.Children.Add(textBlock);
		}
		dockPanel.Children.Add(stackPanel);
		return dockPanel;
	}
}
