using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using AtelierPC.Core.Diagnostics;
using AtelierPC.Core.Model;
using AtelierPC.Core.Reports;
using AtelierPC.Dialogs;

namespace AtelierPC.ViewModels;

public sealed class DiagnosticViewModel : ObservableObject
{
	private readonly MainViewModel _main;

	private string? _reportPath;

	private string? _summary;

	public ActionCardViewModel FullCard { get; }

	public ObservableCollection<ActionCardViewModel> Cards { get; }

	public ObservableCollection<CheckGroup> Groups { get; } = new ObservableCollection<CheckGroup>();

	public ICommand OpenReportCommand { get; }

	public string? Summary
	{
		get
		{
			return _summary;
		}
		private set
		{
			if (Set(ref _summary, value, "Summary"))
			{
				OnPropertyChanged("HasResults");
			}
		}
	}

	public bool HasResults => _summary != null;

	public bool HasReport => _reportPath != null;

	public DiagnosticViewModel(MainViewModel main)
	{
		_main = main;
		FullCard = main.Card("diagnostic-complet");
		Cards = new ObservableCollection<ActionCardViewModel>(main.CardsFor(AppPage.Diagnostic, "diagnostic-complet"));
		OpenReportCommand = new RelayCommand(() =>
		{
			OpenFile(_reportPath);
		}, () => _reportPath != null);
	}

	public void SetOutcome(DiagnosticOutcome o, string? reportPath)
	{
		Groups.Clear();
		foreach (IGrouping<string, CheckItem> item in from c in o.Checks
			group c by c.Category)
		{
			Groups.Add(new CheckGroup(item.Key, (from c in item
				orderby c.Status descending
				select new CheckRow(c)).ToList()));
		}
		int value = Enumerable.Count(o.Checks, (CheckItem c) => c.Status == CheckStatus.Probleme);
		int value2 = Enumerable.Count(o.Checks, (CheckItem c) => c.Status == CheckStatus.Attention);
		Summary = $"Diagnostic du {DateTime.Now:dd/MM/yyyy à HH:mm} · note {o.Score.Total}/100 ({o.Score.Grade}) · {value} problème(s), {value2} point(s) d'attention, {Enumerable.Count(o.Checks, (CheckItem c) => c.Status == CheckStatus.Ok)} point(s) en ordre.";
		_reportPath = reportPath;
		OnPropertyChanged("HasReport");
		CommandManager.InvalidateRequerySuggested();
	}

	public Task RefreshAsync()
	{
		return Task.WhenAll(Cards.Select((ActionCardViewModel c) => c.RefreshStateAsync()));
	}

	public static void OpenFile(string? path)
	{
		if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
		{
			return;
		}
		try
		{
			Process.Start(new ProcessStartInfo(path)
			{
				UseShellExecute = true
			})?.Dispose();
		}
		catch (Exception ex)
		{
			DialogService.Inform("Ouverture impossible", ex.Message, DialogKind.Error);
		}
	}
}
