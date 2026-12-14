using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;
using AtelierPC.Services;

namespace AtelierPC.Dialogs;

public partial class OfficeDialog : Window, IComponentConnector
{
	private readonly List<RadioButton> _choices = new List<RadioButton>();

	private readonly OfficeSettings _office;

	private readonly string _setupPath;

	private bool _syncing;

	public OfficeRequest? Request { get; private set; }

	private OfficeProduct? Selected
	{
		get
		{
			int num = _choices.FindIndex((RadioButton c) => c.IsChecked == true);
			if (num < 0 || num >= _office.Products.Count)
			{
				return null;
			}
			return _office.Products[num];
		}
	}

	public OfficeDialog(OfficeSettings office, string setupPath)
	{
		InitializeComponent();
		ThemeService.Attach(this);
		_setupPath = setupPath;
		_office = office;
		for (int i = 0; i < office.Products.Count; i++)
		{
			RadioButton radioButton = new RadioButton
			{
				Style = (Style)FindResource("Option.Card"),
				GroupName = "office",
				Content = new TextBlock
				{
					Text = office.Products[i].Label,
					TextWrapping = TextWrapping.Wrap
				},
				IsChecked = (i == 0),
				Tag = i
			};
			radioButton.Checked += (object _, RoutedEventArgs _) =>
			{
				UpdateKeyPanel();
			};
			_choices.Add(radioButton);
			ProductList.Items.Add(radioButton);
		}
		if (_choices.Count == 0)
		{
			ProductList.Items.Add(new TextBlock
			{
				Text = "Aucune édition configurée dans config\\settings.json.",
				Style = (Style)FindResource("Text.Muted")
			});
			LaunchButton.IsEnabled = false;
		}
		UpdateOdtWarning();
		UpdateKeyPanel();
		Loaded += (object _, RoutedEventArgs _) =>
		{
			if (KeyPanel.Visibility == Visibility.Visible)
			{
				KeyBox.Focus();
			}
		};
		Closed += (object? _, EventArgs _) =>
		{
			ClearKey();
		};
	}

	private void UpdateOdtWarning()
	{
		bool flag = ActivateOnly.IsChecked != true && !File.Exists(_setupPath);
		OdtWarning.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
		OdtWarningText.Text = "Office Deployment Tool introuvable. Téléchargez-le sur le site de Microsoft et copiez setup.exe dans :\n" + _setupPath;
	}

	private void UpdateKeyPanel()
	{
		OfficeProduct selected = Selected;
		bool valueOrDefault = ActivateOnly.IsChecked == true;
		bool flag = selected?.KeyNeeded ?? false;
		KeyPanel.Visibility = ((!(flag | valueOrDefault)) ? Visibility.Collapsed : Visibility.Visible);
		KeyCaption.Text = (flag ? "CLÉ DE LICENCE (25 CARACTÈRES)" : "CLÉ DE PRODUIT (25 CARACTÈRES), POUR UNE ACTIVATION PAR CLÉ");
		AccountInfo.Visibility = (flag ? Visibility.Collapsed : Visibility.Visible);
		AccountInfoText.Text = ((selected != null && selected.IsSubscription) ? "Aucune clé à saisir : après l'installation, ouvrez Word et connectez-vous avec le compte Microsoft qui porte l'abonnement du client." : "Aucune clé à saisir : après l'installation, ouvrez Word et connectez-vous avec le compte Microsoft du client (ou saisissez la clé de la carte d'achat quand Word la demande).");
		ErrorText.Visibility = Visibility.Collapsed;
	}

	private void OnActivateOnlyChanged(object sender, RoutedEventArgs e)
	{
		UpdateOdtWarning();
		if (_office != null)
		{
			UpdateKeyPanel();
		}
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
		if (!_syncing)
		{
			ErrorText.Visibility = Visibility.Collapsed;
		}
	}

	private void OnKeyTextChanged(object sender, TextChangedEventArgs e)
	{
		if (!_syncing)
		{
			ErrorText.Visibility = Visibility.Collapsed;
		}
	}

	private string CurrentKey()
	{
		if (ShowKey.IsChecked != true)
		{
			return KeyBox.Password;
		}
		return KeyText.Text;
	}

	private void OnLaunch(object sender, RoutedEventArgs e)
	{
		OfficeProduct? selected = Selected;
		bool valueOrDefault = ActivateOnly.IsChecked == true;
		bool flag = (selected?.KeyNeeded ?? false) | valueOrDefault;
		string text = ((KeyPanel.Visibility == Visibility.Visible) ? CurrentKey() : string.Empty);
		string text2 = null;
		if (!string.IsNullOrWhiteSpace(text) | flag)
		{
			text2 = OfficeRequest.NormalizeKey(text);
			if (text2 == null)
			{
				ErrorText.Text = (string.IsNullOrWhiteSpace(text) ? "Cette édition demande une clé de licence." : "Format invalide : 25 lettres ou chiffres attendus (les tirets sont facultatifs).");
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
		int val = _choices.FindIndex((RadioButton c) => c.IsChecked == true);
		Request = new OfficeRequest
		{
			ProductIndex = Math.Max(0, val),
			ActivateOnly = valueOrDefault,
			Key = text2
		};
		DialogResult = true;
	}

	private void ClearKey()
	{
		KeyBox.Clear();
		KeyText.Clear();
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "10.0.16.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
