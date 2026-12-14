using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using AtelierPC.Core.Config;
using AtelierPC.Core.Diagnostics;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Info;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Services;

namespace AtelierPC.ViewModels;

public sealed class HomeViewModel : ObservableObject
{
	private readonly MainViewModel _main;

	private bool _isLoading = true;

	private string _subtitle = "Lecture de la fiche du poste…";

	private PcScoreResult? _score;

	private ICommand? _goToScore;

	public ActionCardViewModel StandardCard { get; }

	public ObservableCollection<InfoCard> Cards { get; } = new ObservableCollection<InfoCard>();

	public bool HasScore => _score != null;

	public string ScoreValue
	{
		get
		{
			if (_score != null)
			{
				return $"{_score.Total}/100";
			}
			return "—";
		}
	}

	public string ScoreGrade
	{
		get
		{
			if (_score != null)
			{
				return _score.Grade;
			}
			return "Pas encore calculée";
		}
	}

	public string ScoreDetail
	{
		get
		{
			if (_score != null)
			{
				return $"{_score.Date:dd/MM/yyyy à HH:mm} · {((_score.Recommendations.Count == 0) ? "aucune recommandation" : $"{_score.Recommendations.Count} recommandation(s)")}";
			}
			return "Lancez le diagnostic complet pour noter ce PC.";
		}
	}

	public string ScoreKind
	{
		get
		{
			if (_score != null)
			{
				if (_score.Total < 85)
				{
					if (_score.Total < 70)
					{
						if (_score.Total < 50)
						{
							return "error";
						}
						return "warn";
					}
					return "info";
				}
				return "ok";
			}
			return "muted";
		}
	}

	public ICommand GoToScoreCommand => _goToScore ?? (_goToScore = new RelayCommand(() =>
	{
		_main.CurrentPageKey = "note";
	}));

	public ObservableCollection<string> Warnings { get; } = new ObservableCollection<string>();

	public ObservableCollection<RecentItem> Recent { get; } = new ObservableCollection<RecentItem>();

	public ICommand RefreshCommand { get; }

	public string StandardSoftware => string.Join(" · ", (from s in _main.Services.Settings.Software
		where s.Default
		select s.Name).Concat(new string[3] { "Windows Update", "winget", "Defender" }));

	public bool IsLoading
	{
		get
		{
			return _isLoading;
		}
		private set
		{
			Set(ref _isLoading, value, "IsLoading");
		}
	}

	public string Subtitle
	{
		get
		{
			return _subtitle;
		}
		private set
		{
			Set(ref _subtitle, value, "Subtitle");
		}
	}

	public bool HasWarnings => Warnings.Count > 0;

	public bool HasRecent => Recent.Count > 0;

	public HomeViewModel(MainViewModel main)
	{
		_main = main;
		StandardCard = main.Card("preparation-standard");
		RefreshCommand = new AsyncCommand(LoadAsync, () => !IsLoading);
	}

	public void RefreshScore()
	{
		_score = new ScoreStore(_main.Services.Paths).Load(_main.MachineName);
		string[] array = new string[5] { "HasScore", "ScoreValue", "ScoreGrade", "ScoreDetail", "ScoreKind" };
		foreach (string name in array)
		{
			OnPropertyChanged(name);
		}
	}

	public async Task LoadAsync()
	{
		IsLoading = true;
		Cards.Clear();
		SystemSnapshot s = null;
		try
		{
			s = await _main.Services.Runner.ReadSystemAsync();
		}
		catch (Exception ex)
		{
			_main.Services.Logger.Write(LogLevel.Warn, "Fiche du poste", ex.Message);
		}
		_main.System = s;
		BuildCards(s);
		RebuildWarnings();
		RefreshRecent();
		RefreshScore();
		OnPropertyChanged("StandardSoftware");
		IsLoading = false;
	}

	private void BuildCards(SystemSnapshot? s)
	{
		if (s == null)
		{
			Subtitle = "Poste " + _main.MachineName + " · fiche du poste indisponible";
			Cards.Add(new InfoCard("Fiche du poste", "Indisponible", "PowerShell n'a pas pu lire les informations du poste. Voir le journal.", "warn"));
			return;
		}
		string value = ((AppDomain.CurrentDomain.BaseDirectory.Length >= 2) ? AppDomain.CurrentDomain.BaseDirectory.Substring(0, 2) : "");
		Subtitle = $"Poste {s.ComputerName ?? _main.MachineName} · {s.OsCaption?.Replace("Microsoft ", "")} {s.OsDisplayVersion} · lancé depuis {value}";
		int? num = s.DaysSinceLastUpdate(DateTime.Today);
		string text = num switch
		{
			null => "dernière mise à jour inconnue", 
			0 => "mis à jour aujourd'hui", 
			1 => "mis à jour hier", 
			_ => $"dernière mise à jour il y a {num} jours", 
		};
		bool? osActivated = s.OsActivated;
		string text2;
		if (osActivated.HasValue)
		{
			text2 = ((osActivated != true) ? "Non activé" : "Activé");
		}
		else
		{
			text2 = "Activation inconnue";
		}
		string text3 = text2;
		Cards.Add(new InfoCard("Système", (s.OsCaption?.Replace("Microsoft ", "") + " " + s.OsDisplayVersion).Trim(), text3 + " · " + text, (s.OsActivated == false || num > 45) ? "warn" : "muted"));
		ObservableCollection<InfoCard> cards = Cards;
		string text4 = (s.Manufacturer + " " + s.Model).Trim();
		cards.Add(new InfoCard("Poste", (text4 != null && text4.Length > 0) ? text4 : "Inconnu", string.IsNullOrWhiteSpace(s.SerialNumber) ? "Numéro de série non renseigné" : ("N° de série : " + s.SerialNumber), "muted"));
		ObservableCollection<InfoCard> cards2 = Cards;
		string value2 = ShortCpu(s.CpuName);
		string detail = $"{s.CpuCores} cœurs, {s.CpuThreads} threads · {s.RamGb?.ToString("0.#", CultureInfo.GetCultureInfo("fr-FR"))} Go de mémoire";
		double? ramGb = s.RamGb;
		cards2.Add(new InfoCard("Processeur et mémoire", value2, detail, (ramGb.HasValue && ramGb.GetValueOrDefault() < 7.5) ? "warn" : "muted"));
		double? systemDriveFreePercent = s.SystemDriveFreePercent;
		string systemDiskHealth = s.SystemDiskHealth;
		switch (systemDiskHealth)
		{
		case "Healthy":
			text2 = "bonne";
			break;
		case null:
		case "":
			text2 = "inconnue";
			break;
		default:
			text2 = systemDiskHealth;
			break;
		}
		string text5 = text2;
		ObservableCollection<InfoCard> cards3 = Cards;
		text2 = (s.SystemDiskModel ?? "Disque système") + ((string.IsNullOrWhiteSpace(s.SystemDiskMedia) || s.SystemDiskMedia == "Unspecified") ? "" : (" (" + s.SystemDiskMedia + ")"));
		string detail2 = "Santé : " + text5 + " · " + ((!systemDriveFreePercent.HasValue) ? "espace libre inconnu" : $"{systemDriveFreePercent} % libre");
		string systemDiskHealth2 = s.SystemDiskHealth;
		bool flag = ((systemDiskHealth2 == null || systemDiskHealth2 == "Healthy") ? true : false);
		cards3.Add(new InfoCard("Stockage", text2, detail2, (!flag || systemDriveFreePercent < 10.0) ? "warn" : "ok"));
		string value3 = s.BitLockerProtection switch
		{
			1 => "BitLocker actif sur " + Environment.GetEnvironmentVariable("SystemDrive"), 
			0 => "BitLocker désactivé", 
			_ => "BitLocker indisponible", 
		};
		osActivated = s.DefenderRealtime;
		if (osActivated.HasValue)
		{
			systemDiskHealth2 = ((osActivated != true) ? "Defender : protection en temps réel DÉSACTIVÉE" : "Defender : protection en temps réel active");
		}
		else
		{
			systemDiskHealth2 = "Defender absent (autre antivirus ?)";
		}
		string detail3 = systemDiskHealth2;
		Cards.Add(new InfoCard("Sécurité", value3, detail3, (s.DefenderRealtime == false) ? "warn" : "ok"));
		Cards.Add(new InfoCard("Réseau", (s.NetworkAdapter == null) ? "Aucune connexion active" : (s.NetworkAdapter + " · " + s.IpAddress), (s.InternetReachable == true) ? "Internet accessible" : "Pas d'accès à Internet", (s.InternetReachable == true) ? "ok" : "warn"));
	}

	private static string ShortCpu(string? name)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			return "Processeur inconnu";
		}
		return name.Replace("(R)", "").Replace("(TM)", "").Replace("(tm)", "")
			.Replace(" CPU", "")
			.Replace("  ", " ")
			.Trim();
	}

	public void RebuildWarnings()
	{
		Warnings.Clear();
		AppServices services = _main.Services;
		if (!_main.IsAdmin)
		{
			Warnings.Add("AtelierPC n'a pas les droits administrateur : relancez-le et acceptez l'invite Windows.");
		}
		if (services.Preferences.Simulation)
		{
			Warnings.Add("Mode simulation actif : aucune action ne modifie réellement le poste (Paramètres).");
		}
		foreach (string startupWarning in services.StartupWarnings)
		{
			Warnings.Add(startupWarning);
		}
		if (_main.RunsAsDifferentUser)
		{
			Warnings.Add($"AtelierPC tourne sous le compte {_main.System?.CurrentUser} et non sous celui de la session ouverte ({_main.System?.ExplorerUser}) : les réglages de personnalisation s'appliqueraient au mauvais compte.");
		}
		if (new SystemTools().FindWinget() == null)
		{
			Warnings.Add("winget est absent : l'installation et la mise à jour des logiciels sont impossibles (voir Préparation › Installer winget).");
		}
		int? num = _main.System?.DaysSinceLastUpdate(DateTime.Today);
		if (num.HasValue && num.GetValueOrDefault() > 45)
		{
			Warnings.Add("Aucune mise à jour Windows installée depuis plus de 45 jours.");
		}
		if (SmartService.FindSmartctl(services.Paths) == null)
		{
			Warnings.Add("Outil SMART absent de la clé (Outils\\smartmontools\\smartctl.exe) : la santé des disques sera seulement résumée par Windows.");
		}
		if (File.Exists(Path.Combine(services.Paths.StateDir, FileLogSink.SafeName(_main.MachineName) + "_windows_cible.json")))
		{
			Warnings.Add("Une version cible de Windows est configurée sur ce PC : pensez à « Retirer la cible » (Préparation › Mettre à niveau Windows) une fois la mise à niveau terminée.");
		}
		OnPropertyChanged("HasWarnings");
	}

	public void RefreshRecent()
	{
		Recent.Clear();
		foreach (LogHistory.RecentAction item in LogHistory.ReadRecent(_main.Services.Paths.LogsDir, _main.MachineName, 6))
		{
			string kind = item.Status switch
			{
				ActionStatus.Reussi => "ok", 
				ActionStatus.ReussiAvecAvertissements => "warn", 
				ActionStatus.Echec => "error", 
				_ => "muted", 
			};
			string value = ((item.Time.Date == DateTime.Today) ? "Aujourd'hui" : item.Time.ToString("dd/MM"));
			Recent.Add(new RecentItem(item.Action, $"{value} {item.Time:HH:mm} · {item.Technician} · {LogEntry.StatusLabel(item.Status)}", kind));
		}
		OnPropertyChanged("HasRecent");
	}
}
