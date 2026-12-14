using System.Windows;

namespace AtelierPC.Dialogs;

public static class DialogService
{
	public static Window? Owner
	{
		get
		{
			Window window = Application.Current?.MainWindow;
			if (window == null || !window.IsLoaded)
			{
				return null;
			}
			return window;
		}
	}

	public static bool Confirm(string title, string message, string confirmText = "Continuer", DialogKind kind = DialogKind.Warning)
	{
		ConfirmDialog confirmDialog = new ConfirmDialog(title, message, confirmText, "Annuler", kind)
		{
			Owner = Owner
		};
		if (confirmDialog.Owner == null)
		{
			confirmDialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		}
		return confirmDialog.ShowDialog() == true;
	}

	public static void Inform(string title, string message, DialogKind kind = DialogKind.Info)
	{
		ConfirmDialog confirmDialog = new ConfirmDialog(title, message, "OK", null, kind)
		{
			Owner = Owner
		};
		if (confirmDialog.Owner == null)
		{
			confirmDialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		}
		confirmDialog.ShowDialog();
	}

	public static T Show<T>(T dialog) where T : Window
	{
		dialog.Owner = Owner;
		if (dialog.Owner == null)
		{
			dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		}
		return dialog;
	}
}
