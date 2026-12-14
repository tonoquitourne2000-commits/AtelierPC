using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using AtelierPC.Core.Config;
using AtelierPC.Services;

namespace AtelierPC.Dialogs;

public partial class TechnicianDialog : Window, IComponentConnector
{
	private readonly List<RadioButton> _choices = new List<RadioButton>();

	public string? SelectedName { get; private set; }

	public TechnicianDialog(IReadOnlyList<string> technicians, string? current, bool allowCancel)
	{
		InitializeComponent();
		ThemeService.Attach(this);
		if (!allowCancel)
		{
			CancelButton.Content = "Quitter";
		}
		foreach (string technician in technicians)
		{
			RadioButton radioButton = new RadioButton
			{
				Style = (Style)FindResource("Option.Card"),
				GroupName = "tech",
				Content = technician,
				IsChecked = string.Equals(technician, current, StringComparison.OrdinalIgnoreCase)
			};
			radioButton.Checked += (object _, RoutedEventArgs _) =>
			{
				NewName.Text = string.Empty;
			};
			_choices.Add(radioButton);
			ExistingList.Items.Add(radioButton);
		}
		if (_choices.Count > 0 && !_choices.Any((RadioButton c) => c.IsChecked == true))
		{
			_choices[0].IsChecked = true;
		}
		NewName.TextChanged += (object _, TextChangedEventArgs _) =>
		{
			ErrorText.Visibility = Visibility.Collapsed;
			if (NewName.Text.Length > 0)
			{
				foreach (RadioButton choice in _choices)
				{
					choice.IsChecked = false;
				}
			}
		};
		Loaded += (object _, RoutedEventArgs _) =>
		{
			if (_choices.Count == 0)
			{
				NewName.Focus();
			}
		};
	}

	private void OnContinue(object sender, RoutedEventArgs e)
	{
		string text = Preferences.CleanName(NewName.Text);
		string text2 = ((text.Length > 0) ? text : (_choices.FirstOrDefault((RadioButton c) => c.IsChecked == true)?.Content as string));
		if (string.IsNullOrWhiteSpace(text2))
		{
			ErrorText.Text = "Saisissez votre nom ou choisissez-le dans la liste.";
			ErrorText.Visibility = Visibility.Visible;
		}
		else
		{
			SelectedName = text2;
			DialogResult = true;
		}
	}
}
