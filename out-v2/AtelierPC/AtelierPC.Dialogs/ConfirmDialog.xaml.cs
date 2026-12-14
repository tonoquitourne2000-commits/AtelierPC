using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using AtelierPC.Services;

namespace AtelierPC.Dialogs;

public partial class ConfirmDialog : Window, IComponentConnector
{
	public ConfirmDialog(string title, string message, string confirmText, string? cancelText, DialogKind kind)
	{
		InitializeComponent();
		ThemeService.Attach(this);
		TitleText.Text = title;
		MessageText.Text = message;
		ConfirmButton.Content = confirmText;
		if (cancelText == null)
		{
			CancelButton.Visibility = Visibility.Collapsed;
		}
		else
		{
			CancelButton.Content = cancelText;
		}
		(string, string, string) tuple;
		switch (kind)
		{
		case DialogKind.Warning:
		case DialogKind.Danger:
			tuple = ("Badge.Sens.Bg", "Badge.Sens.Fg", "Icon.Warning");
			break;
		case DialogKind.Success:
			tuple = ("Badge.Safe.Bg", "Badge.Safe.Fg", "Icon.Check");
			break;
		case DialogKind.Error:
			tuple = ("Status.Error.Bg", "Status.Error", "Icon.Warning");
			break;
		default:
			tuple = ("Badge.Mod.Bg", "Badge.Mod.Fg", "Icon.Info");
			break;
		}
		var (name, name2, resourceKey) = tuple;
		IconBg.SetResourceReference(Control.BackgroundProperty, name);
		IconGlyph.SetResourceReference(Control.ForegroundProperty, name2);
		IconGlyph.Data = (Geometry)FindResource(resourceKey);
		if (kind == DialogKind.Danger)
		{
			ConfirmButton.Style = (Style)FindResource("Btn.Lab");
		}
		if (kind == DialogKind.Danger && cancelText != null)
		{
			ConfirmButton.IsDefault = false;
			CancelButton.IsDefault = true;
		}
	}

	private void OnConfirm(object sender, RoutedEventArgs e)
	{
		DialogResult = true;
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "10.0.16.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
