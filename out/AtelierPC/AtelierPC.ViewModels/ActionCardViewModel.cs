using System;
using System.Threading.Tasks;
using System.Windows.Input;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;

namespace AtelierPC.ViewModels;

public sealed class ActionCardViewModel : ObservableObject
{
	private readonly MainViewModel _main;

	private string? _state;

	private string? _lastResult;

	private string _lastResultKind = "none";

	private bool _isRunning;

	public ActionDefinition Definition { get; }

	public ICommand ReportCommand => new RelayCommand(() =>
	{
		_main.Reports.Filter = Title;
		_main.CurrentPageKey = "rapports";
	});

	public string Title => Definition.Title;

	public string Description => Definition.Description;

	public string? Note => Definition.Note;

	public bool HasNote => !string.IsNullOrWhiteSpace(Definition.Note);

	public string RunLabel => Definition.RunLabel;

	public string UndoLabel => Definition.UndoLabel;

	public bool HasUndo => Definition.Undo != null;

	public string? Duration
	{
		get
		{
			if (Definition.EstimatedDuration != null)
			{
				return "Durée : " + Definition.EstimatedDuration;
			}
			return null;
		}
	}

	public bool HasDuration => Definition.EstimatedDuration != null;

	public string RiskKind => Definition.Risk switch
	{
		RiskLevel.SansRisque => "safe", 
		RiskLevel.Sensible => "sens", 
		_ => "mod", 
	};

	public string RiskText => Definition.Risk switch
	{
		RiskLevel.SansRisque => "Sans risque", 
		RiskLevel.Sensible => "Sensible", 
		_ => "Modifie le système", 
	};

	public string? State
	{
		get
		{
			return _state;
		}
		private set
		{
			if (Set(ref _state, value, "State"))
			{
				OnPropertyChanged("HasState");
			}
		}
	}

	public bool HasState => !string.IsNullOrWhiteSpace(_state);

	public string? LastResult
	{
		get
		{
			return _lastResult;
		}
		private set
		{
			if (Set(ref _lastResult, value, "LastResult"))
			{
				OnPropertyChanged("HasLastResult");
			}
		}
	}

	public bool HasLastResult => !string.IsNullOrWhiteSpace(_lastResult);

	public string LastResultKind
	{
		get
		{
			return _lastResultKind;
		}
		private set
		{
			Set(ref _lastResultKind, value, "LastResultKind");
		}
	}

	public bool IsRunning
	{
		get
		{
			return _isRunning;
		}
		set
		{
			Set(ref _isRunning, value, "IsRunning");
		}
	}

	public ICommand RunCommand { get; }

	public ICommand UndoCommand { get; }

	public ActionCardViewModel(MainViewModel main, ActionDefinition definition)
	{
		_main = main;
		Definition = definition;
		RunCommand = new AsyncCommand((object? p) => _main.RunActionAsync(this, undo: false, p), (object? _) => !_main.IsBusy);
		UndoCommand = new AsyncCommand((object? p) => _main.RunActionAsync(this, undo: true, p), (object? _) => !_main.IsBusy && HasUndo);
	}

	public void SetResult(ActionResult r)
	{
		LastResultKind = r.Status switch
		{
			ActionStatus.Reussi => "ok", 
			ActionStatus.ReussiAvecAvertissements => "warn", 
			ActionStatus.Echec => "error", 
			_ => "none", 
		};
		LastResult = $"{DateTime.Now:HH:mm} · {LogEntry.StatusLabel(r.Status)} : {r.Message}";
	}

	public async Task RefreshStateAsync()
	{
		if (Definition.ReadState == null)
		{
			return;
		}
		try
		{
			ActionContext ctx = _main.Services.Runner.CreateReadContext(Definition.Title);
			string text = await Task.Run(() => Definition.ReadState(ctx));
			State = ((text == null) ? null : ("État actuel : " + text));
		}
		catch (Exception)
		{
			State = "État actuel : inconnu";
		}
	}
}
