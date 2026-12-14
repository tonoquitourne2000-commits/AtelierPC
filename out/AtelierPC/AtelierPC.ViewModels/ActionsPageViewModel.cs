using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using AtelierPC.Core.Actions;
using AtelierPC.Core.Info;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;

namespace AtelierPC.ViewModels;

public sealed class ActionsPageViewModel : ObservableObject
{
	private readonly MainViewModel _main;

	public MainViewModel Main => _main;

	public string Title { get; }

	public string Subtitle { get; }

	public AppPage Page { get; }

	public ObservableCollection<ActionCardViewModel> Cards { get; }

	public string? Warning
	{
		get
		{
			if (Page != AppPage.Personnalisation || !_main.RunsAsDifferentUser)
			{
				if (Page == AppPage.Personnalisation)
				{
					SystemSnapshot? system = _main.System;
					if (system != null && system.IsWindows11 == false)
					{
						return "Ce poste est sous Windows 10 : le clic droit classique et l'alignement de la barre des tâches ne le concernent pas.";
					}
				}
				return null;
			}
			return $"AtelierPC tourne sous le compte {_main.System?.CurrentUser}, alors que la session ouverte est celle de {_main.System?.ExplorerUser}. Les réglages « compte Windows en cours » (clic droit, barre des tâches) s'appliqueraient au mauvais compte : ouvrez AtelierPC depuis la session du client avec un compte administrateur.";
		}
	}

	public bool DesktopPage => Page == AppPage.Personnalisation;

	public DesktopRow[] Icons { get; } = DesktopIcon.All.Select((DesktopIcon i) => new DesktopRow(i)).ToArray();

	public bool HasWarning => Warning != null;

	public ActionsPageViewModel(MainViewModel main, AppPage page, string title, string subtitle)
	{
		_main = main;
		Page = page;
		Title = title;
		Subtitle = subtitle;
		Cards = new ObservableCollection<ActionCardViewModel>(main.CardsFor(page));
	}

	public void ChangeIcons(DesktopRow? row, bool show)
	{
		AppLogger logger = _main.Services.Logger;
		if (_main.IsBusy || _main.IsSimulation || _main.RunsAsDifferentUser || _main.System == null)
		{
			logger.Write(LogLevel.Warn, "Bureau", "Modification bloquée. Vérifiez la session, le mode simulation et les opérations en cours.");
			return;
		}
		DesktopRow[] array = ((row == null) ? Icons.Where((DesktopRow i) => i.Selected).ToArray() : new DesktopRow[1] { row });
		if (array.Length == 0)
		{
			logger.Write(LogLevel.Warn, "Bureau", "Sélectionnez une icône.");
			return;
		}
		DesktopRow[] array2 = array;
		foreach (DesktopRow desktopRow in array2)
		{
			try
			{
				desktopRow.Write(show);
				desktopRow.Read();
				logger.Write(LogLevel.Info, "Bureau", desktopRow.Name + " · " + desktopRow.State);
			}
			catch (Exception ex)
			{
				desktopRow.Read();
				logger.Write(LogLevel.Error, "Bureau", desktopRow.Name + " · " + ex.Message);
			}
		}
		DesktopRow.RefreshShell();
	}

	public async Task RefreshStatesAsync()
	{
		if (DesktopPage)
		{
			DesktopRow[] icons = Icons;
			for (int i = 0; i < icons.Length; i++)
			{
				icons[i].Read();
			}
		}
		OnPropertyChanged("Warning");
		OnPropertyChanged("HasWarning");
		await Task.WhenAll(Cards.Select((ActionCardViewModel c) => c.RefreshStateAsync()));
	}
}
