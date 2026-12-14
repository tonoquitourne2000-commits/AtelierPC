using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using AtelierPC.Core.Info;
using AtelierPC.Core.Model;

namespace AtelierPC.ViewModels;

public sealed class ActionsPageViewModel : ObservableObject
{
	private readonly MainViewModel _main;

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

	public bool HasWarning => Warning != null;

	public ActionsPageViewModel(MainViewModel main, AppPage page, string title, string subtitle)
	{
		_main = main;
		Page = page;
		Title = title;
		Subtitle = subtitle;
		Cards = new ObservableCollection<ActionCardViewModel>(main.CardsFor(page));
	}

	public async Task RefreshStatesAsync()
	{
		OnPropertyChanged("Warning");
		OnPropertyChanged("HasWarning");
		await Task.WhenAll(Cards.Select((ActionCardViewModel c) => c.RefreshStateAsync()));
	}
}
