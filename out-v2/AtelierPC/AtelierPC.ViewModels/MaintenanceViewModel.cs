using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using AtelierPC.Core.Diagnostics;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;

namespace AtelierPC.ViewModels;

public sealed class MaintenanceViewModel : ObservableObject
{
	private readonly MainViewModel _main;

	private bool _loadingStartup;

	private string? _startupInfo;

	private readonly ActionCardViewModel _setCard;

	public ObservableCollection<ActionCardViewModel> Cards { get; }

	public ObservableCollection<StartupRow> Startup { get; } = new ObservableCollection<StartupRow>();

	public ICommand ToggleStartupCommand { get; }

	public ICommand RefreshStartupCommand { get; }

	public bool LoadingStartup
	{
		get
		{
			return _loadingStartup;
		}
		private set
		{
			Set(ref _loadingStartup, value, "LoadingStartup");
		}
	}

	public string? StartupInfo
	{
		get
		{
			return _startupInfo;
		}
		private set
		{
			Set(ref _startupInfo, value, "StartupInfo");
		}
	}

	public MaintenanceViewModel(MainViewModel main)
	{
		_main = main;
		Cards = new ObservableCollection<ActionCardViewModel>(main.CardsFor(AppPage.Maintenance));
		_setCard = main.Card("demarrage-modifier");
		ToggleStartupCommand = new AsyncCommand(ToggleAsync, (object? p) => !_main.IsBusy && p is StartupRow);
		RefreshStartupCommand = new AsyncCommand(RefreshStartupAsync, () => !LoadingStartup);
	}

	public async Task RefreshAsync()
	{
		await Task.WhenAll(Cards.Select((ActionCardViewModel c) => c.RefreshStateAsync()));
		await RefreshStartupAsync();
	}

	public async Task RefreshStartupAsync()
	{
		if (LoadingStartup)
		{
			return;
		}
		LoadingStartup = true;
		try
		{
			ActionContext ctx = _main.Services.Runner.CreateReadContext("Programmes au démarrage");
			ActionResult actionResult = await Task.Run(() => PcDiagnosticActions.RunStartupList(ctx));
			Startup.Clear();
			if (actionResult.Data is List<StartupItem> source)
			{
				foreach (StartupItem item in source.OrderBy((StartupItem i) => !i.Enabled).ThenBy((StartupItem i) => i.Name, StringComparer.CurrentCultureIgnoreCase))
				{
					Startup.Add(new StartupRow(item, ToggleStartupCommand));
				}
			}
			StartupInfo = ((actionResult.Status == ActionStatus.Echec) ? actionResult.Message : actionResult.Message);
		}
		catch (Exception ex)
		{
			StartupInfo = "Lecture impossible : " + ex.Message;
		}
		finally
		{
			LoadingStartup = false;
		}
	}

	private async Task ToggleAsync(object? p)
	{
		if (p is StartupRow startupRow)
		{
			StartupItem startupItem = new StartupItem
			{
				Location = startupRow.Item.Location,
				LocationLabel = startupRow.Item.LocationLabel,
				Name = startupRow.Item.Name,
				Command = startupRow.Item.Command,
				Enabled = !startupRow.Item.Enabled
			};
			await _main.RunActionAsync(_setCard, undo: false, new ActionInputs
			{
				StartupItem = startupItem
			});
			await RefreshStartupAsync();
		}
	}
}
