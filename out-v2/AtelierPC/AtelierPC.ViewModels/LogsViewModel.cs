using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using AtelierPC.Core.Logging;

namespace AtelierPC.ViewModels;

public sealed class LogsViewModel : ObservableObject
{
	private readonly MainViewModel _main;

	private LogFileRow? _selected;

	private string _content = string.Empty;

	public ObservableCollection<LogFileRow> Files { get; } = new ObservableCollection<LogFileRow>();

	public ICommand RefreshCommand { get; }

	public ICommand OpenLogsCommand { get; }

	public ICommand OpenReportsCommand { get; }

	public string Location => _main.Services.Paths.LogsDir;

	public LogFileRow? Selected
	{
		get
		{
			return _selected;
		}
		set
		{
			if (Set(ref _selected, value, "Selected"))
			{
				LoadContent();
			}
		}
	}

	public string Content
	{
		get
		{
			return _content;
		}
		private set
		{
			Set(ref _content, value, "Content");
		}
	}

	public LogsViewModel(MainViewModel main)
	{
		_main = main;
		RefreshCommand = new RelayCommand(Refresh);
		OpenLogsCommand = new RelayCommand(() =>
		{
			MainViewModel.OpenInExplorer(_main.Services.Paths.LogsDir);
		});
		OpenReportsCommand = new RelayCommand(() =>
		{
			MainViewModel.OpenInExplorer(_main.Services.Paths.ReportsDir);
		});
	}

	public void Refresh()
	{
		string keep = _selected?.Path;
		Files.Clear();
		foreach (LogHistory.LogFileInfo item in LogHistory.ListFiles(_main.Services.Paths.LogsDir))
		{
			string value = ((item.Size >= 1048576) ? $"{(double)item.Size / 1048576.0:0.0} Mo" : $"{Math.Max(1L, item.Size / 1024)} Ko");
			Files.Add(new LogFileRow(item.Path, item.Machine, $"{item.Day:dddd d MMMM yyyy} · {value}"));
		}
		Selected = Files.FirstOrDefault((LogFileRow f) => f.Path == keep) ?? Files.FirstOrDefault();
		LoadContent();
	}

	private void LoadContent()
	{
		if ((object)_selected == null)
		{
			Content = "Aucun journal pour l'instant.";
			return;
		}
		IReadOnlyList<string> readOnlyList = LogHistory.ReadLinesShared(_selected.Path);
		Content = string.Join(Environment.NewLine, readOnlyList.Skip(Math.Max(0, readOnlyList.Count - 3000)));
	}
}
