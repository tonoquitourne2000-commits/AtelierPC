using System.Windows.Input;
using AtelierPC.Core.Diagnostics;

namespace AtelierPC.ViewModels;

public sealed class StartupRow : ObservableObject
{
	public StartupItem Item { get; }

	public string Name => Item.Name;

	public string Location => Item.LocationLabel;

	public string Command => Item.Command;

	public bool Enabled => Item.Enabled;

	public string StateLabel
	{
		get
		{
			if (!Item.Enabled)
			{
				return "Désactivé";
			}
			return "Activé";
		}
	}

	public string ActionLabel
	{
		get
		{
			if (!Item.Enabled)
			{
				return "Activer";
			}
			return "Désactiver";
		}
	}

	public ICommand ToggleCommand { get; }

	public StartupRow(StartupItem item, ICommand toggle)
	{
		Item = item;
		ToggleCommand = toggle;
	}
}
