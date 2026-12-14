using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using AtelierPC.Core.Diagnostics;

namespace AtelierPC.ViewModels;

public sealed class ScoreViewModel : ObservableObject
{
	private readonly MainViewModel _main;

	private PcScoreResult? _score;

	public ActionCardViewModel RunCard { get; }

	public ICommand GoToTestsCommand { get; }

	public ObservableCollection<ScoreCategoryRow> Categories { get; } = new ObservableCollection<ScoreCategoryRow>();

	public ObservableCollection<string> Recommendations { get; } = new ObservableCollection<string>();

	public bool HasScore => _score != null;

	public bool NoScore => _score == null;

	public int Total => _score?.Total ?? 0;

	public string Grade => _score?.Grade ?? string.Empty;

	public string Comment => _score?.Comment ?? string.Empty;

	public string Kind
	{
		get
		{
			if (Total < 85)
			{
				if (Total < 70)
				{
					if (Total < 50)
					{
						return "error";
					}
					return "warn";
				}
				return "info";
			}
			return "ok";
		}
	}

	public string DateText
	{
		get
		{
			if (_score != null)
			{
				return $"Calculée le {_score.Date:dd/MM/yyyy à HH:mm}";
			}
			return string.Empty;
		}
	}

	public bool EstimatedPerformance
	{
		get
		{
			PcScoreResult score = _score;
			if (score != null)
			{
				return !score.UsedBenchmarks;
			}
			return false;
		}
	}

	public bool HasRecommendations => Recommendations.Count > 0;

	public double Angle => (double)Total * 3.6;

	public ScoreViewModel(MainViewModel main)
	{
		_main = main;
		RunCard = main.Card("diagnostic-complet");
		GoToTestsCommand = new RelayCommand(() =>
		{
			_main.CurrentPageKey = "tests";
		});
		Refresh();
	}

	public void Refresh()
	{
		_score = new ScoreStore(_main.Services.Paths).Load(_main.MachineName);
		Categories.Clear();
		Recommendations.Clear();
		if (_score != null)
		{
			foreach (ScoreCategory category in _score.Categories)
			{
				if (!(category.Max <= 0.0))
				{
					string kind;
					if (category.Percent >= 80)
					{
						kind = "ok";
					}
					else
					{
						kind = ((category.Percent >= 50) ? "warn" : "error");
					}
					Categories.Add(new ScoreCategoryRow(category.Name, $"{category.Points.ToString("0.#", CultureInfo.GetCultureInfo("fr-FR"))} / {category.Max:0}", category.Percent, kind, string.Join("\n", category.Details)));
				}
			}
			foreach (string recommendation in _score.Recommendations)
			{
				Recommendations.Add(recommendation);
			}
		}
		string[] array = new string[10] { "HasScore", "NoScore", "Total", "Grade", "Comment", "Kind", "DateText", "EstimatedPerformance", "HasRecommendations", "Angle" };
		foreach (string name in array)
		{
			OnPropertyChanged(name);
		}
	}
}
