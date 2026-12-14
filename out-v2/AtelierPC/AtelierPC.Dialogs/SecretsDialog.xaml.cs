using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using AtelierPC.Core.Info;
using AtelierPC.Services;

namespace AtelierPC.Dialogs;

public partial class SecretsDialog : Window, IComponentConnector
{
	private readonly List<string> _copied = new List<string>();

	public SecretsDialog(IReadOnlyList<RecoveryKeyInfo> keys, string? title = null)
	{
		InitializeComponent();
		if (title != null)
		{
			Title = title;
			Heading.Text = title;
		}
		ThemeService.Attach(this);
		foreach (RecoveryKeyInfo key in keys)
		{
			KeyList.Items.Add(BuildRow(key));
		}
		Closed += (object? _, EventArgs _) =>
		{
			ClearClipboardIfOurs();
		};
	}

	private UIElement BuildRow(RecoveryKeyInfo k)
	{
		Border border = new Border
		{
			Style = (Style)FindResource("Card"),
			Margin = new Thickness(0.0, 0.0, 0.0, 10.0)
		};
		Grid grid = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = new GridLength(1.0, GridUnitType.Star)
				},
				new ColumnDefinition
				{
					Width = GridLength.Auto
				}
			}
		};
		StackPanel stackPanel = new StackPanel();
		UIElementCollection children = stackPanel.Children;
		TextBlock textBlock = new TextBlock();
		string? mountPoint = k.MountPoint;
		textBlock.Text = ((mountPoint != null && mountPoint.EndsWith(':')) ? ("Lecteur " + k.MountPoint + "   ·   identifiant " + k.KeyProtectorId) : (k.MountPoint + "   ·   " + k.KeyProtectorId));
		textBlock.Style = (Style)FindResource("Text.Muted");
		children.Add(textBlock);
		stackPanel.Children.Add(new TextBlock
		{
			Text = k.RecoveryPassword,
			FontFamily = (FontFamily)FindResource("Font.Mono"),
			FontSize = 17.0,
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0),
			TextWrapping = TextWrapping.Wrap
		});
		Grid.SetColumn(stackPanel, 0);
		grid.Children.Add(stackPanel);
		Button copy = new Button
		{
			Content = "Copier",
			Style = (Style)FindResource("Btn.Secondary"),
			Margin = new Thickness(12.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		copy.Click += (object _, RoutedEventArgs _) =>
		{
			try
			{
				Clipboard.SetText(k.RecoveryPassword ?? string.Empty);
				_copied.Add(k.RecoveryPassword ?? string.Empty);
				copy.Content = "Copiée";
			}
			catch (COMException)
			{
				copy.Content = "Réessayer";
			}
		};
		Grid.SetColumn(copy, 1);
		grid.Children.Add(copy);
		border.Child = grid;
		return border;
	}

	private void ClearClipboardIfOurs()
	{
		try
		{
			if (Clipboard.ContainsText() && _copied.Contains(Clipboard.GetText()))
			{
				Clipboard.Clear();
			}
		}
		catch (COMException)
		{
		}
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "10.0.16.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
