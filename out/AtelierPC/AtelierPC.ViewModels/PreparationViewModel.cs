using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;

namespace AtelierPC.ViewModels;

public sealed class PreparationViewModel : ObservableObject
{
	private readonly MainViewModel _main;

	private string? _wingetPath;

	public MainViewModel Main => _main;

	public ActionCardViewModel InstallCard { get; }

	public ActionCardViewModel StandardCard { get; }

	public ObservableCollection<ActionCardViewModel> Cards { get; }

	public ObservableCollection<SoftwareChoice> Software { get; } = new ObservableCollection<SoftwareChoice>();

	public ICommand InstallSelectedCommand { get; }

	public bool WingetFound => _wingetPath != null;

	public string WingetStatus
	{
		get
		{
			if (_wingetPath != null)
			{
				return "winget est disponible sur ce poste.";
			}
			return "winget est absent : utilisez « Installer winget » ci-dessous.";
		}
	}

	public PreparationViewModel(MainViewModel main)
	{
		_main = main;
		InstallCard = main.Card("logiciels-installer");
		StandardCard = main.Card("preparation-standard");
		Cards = new ObservableCollection<ActionCardViewModel>(main.CardsFor(AppPage.Preparation, "logiciels-installer"));
		InstallSelectedCommand = new AsyncCommand(() => _main.RunActionAsync(InstallCard, undo: false, (from s in Software
			where s.IsSelected
			select s.Item).ToList()), () => !_main.IsBusy);
		RebuildSoftware();
		RefreshTools();
	}

	public Task InstallOne(SoftwareChoice choice)
	{
		return _main.RunActionAsync(InstallCard, undo: false, new SoftwareItem[1] { choice.Item });
	}

	public void RebuildSoftware()
	{
		Software.Clear();
		foreach (SoftwareItem item in _main.Services.Settings.Software)
		{
			Software.Add(new SoftwareChoice(item));
		}
	}

	public void RefreshTools()
	{
		_wingetPath = new SystemTools().FindWinget();
		OnPropertyChanged("WingetFound");
		OnPropertyChanged("WingetStatus");
	}

	public async Task RefreshStatesAsync()
	{
		RefreshTools();
		await Task.WhenAll(Cards.Select((ActionCardViewModel c) => c.RefreshStateAsync()));
	}
}
