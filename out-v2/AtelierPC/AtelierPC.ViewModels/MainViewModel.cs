using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using AtelierPC.Core.Actions;
using AtelierPC.Core.Config;
using AtelierPC.Core.Diagnostics;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Info;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Core.State;
using AtelierPC.Dialogs;
using AtelierPC.Services;

namespace AtelierPC.ViewModels;

public sealed class MainViewModel : ObservableObject
{
	public const int MaxLiveLines = 2000;

	private readonly Dictionary<string, ActionCardViewModel> _cards = new Dictionary<string, ActionCardViewModel>();

	private readonly DispatcherTimer _elapsedTimer;

	private readonly Stopwatch _stopwatch = new Stopwatch();

	private CancellationTokenSource? _cts;

	private string _currentPageKey = "accueil";

	private object _currentPage;

	private SystemSnapshot? _system;

	private bool _labActive;

	private string? _labSince;

	private bool _isBusy;

	private string _taskTitle = string.Empty;

	private string _taskStep = string.Empty;

	private double _taskPercent;

	private bool _taskIndeterminate = true;

	private string _taskElapsed = "00:00";

	private bool _canCancel;

	private bool _resultVisible;

	private string _resultKind = "ok";

	private string _resultTitle = string.Empty;

	private string _resultMessage = string.Empty;

	private string? _resultPath;

	private bool _showLogPanel;

	public AppServices Services { get; }

	public ObservableCollection<LiveLogLine> LiveLog { get; } = new ObservableCollection<LiveLogLine>();

	public HomeViewModel Home { get; }

	public PreparationViewModel Preparation { get; }

	public MaintenanceViewModel Maintenance { get; }

	public DiagnosticViewModel Diagnostic { get; }

	public ScoreViewModel Score { get; }

	public SensorsViewModel Sensors { get; }

	public TestsViewModel Tests { get; }

	public RecoveryViewModel Recovery { get; }

	public ActionsPageViewModel Personalization { get; }

	public LogsViewModel Logs { get; }

	public SettingsViewModel Settings { get; }

	public string CurrentPageKey
	{
		get
		{
			return _currentPageKey;
		}
		set
		{
			if (Set(ref _currentPageKey, value, "CurrentPageKey"))
			{
				if (value != "capteurs")
				{
					Sensors.Stop();
				}
				CurrentPage = value switch
				{
					"preparation" => (object)Preparation, 
					"maintenance" => Maintenance, 
					"diagnostic" => Diagnostic, 
					"note" => Score, 
					"capteurs" => Sensors, 
					"tests" => Tests, 
					"recuperation" => Recovery, 
					"personnalisation" => Personalization, 
					"journaux" => Logs, 
					"parametres" => Settings, 
					_ => Home, 
				};
				OnPageShownAsync();
			}
		}
	}

	public object CurrentPage
	{
		get
		{
			return _currentPage;
		}
		private set
		{
			Set(ref _currentPage, value, "CurrentPage");
		}
	}

	public bool IsAdmin { get; }

	public string AppVersion => "AtelierPC " + Services.Version;

	public string Company => Services.Settings.Brand.Company;

	public string MachineName => Services.MachineName;

	public string LogFileDisplay => Services.LogFile;

	public bool IsSimulation => Services.Preferences.Simulation;

	public string Technician => Services.Logger.Technician;

	public SystemSnapshot? System
	{
		get
		{
			return _system;
		}
		set
		{
			if (Set(ref _system, value, "System"))
			{
				OnPropertyChanged("RunsAsDifferentUser");
			}
		}
	}

	public bool RunsAsDifferentUser => System?.RunsAsDifferentUser ?? false;

	public bool LabActive
	{
		get
		{
			return _labActive;
		}
		private set
		{
			Set(ref _labActive, value, "LabActive");
		}
	}

	public string? LabSince
	{
		get
		{
			return _labSince;
		}
		private set
		{
			Set(ref _labSince, value, "LabSince");
		}
	}

	public bool IsBusy
	{
		get
		{
			return _isBusy;
		}
		private set
		{
			if (Set(ref _isBusy, value, "IsBusy"))
			{
				CommandManager.InvalidateRequerySuggested();
			}
		}
	}

	public string TaskTitle
	{
		get
		{
			return _taskTitle;
		}
		private set
		{
			Set(ref _taskTitle, value, "TaskTitle");
		}
	}

	public string TaskStep
	{
		get
		{
			return _taskStep;
		}
		private set
		{
			Set(ref _taskStep, value, "TaskStep");
		}
	}

	public double TaskPercent
	{
		get
		{
			return _taskPercent;
		}
		private set
		{
			Set(ref _taskPercent, value, "TaskPercent");
		}
	}

	public bool TaskIndeterminate
	{
		get
		{
			return _taskIndeterminate;
		}
		private set
		{
			Set(ref _taskIndeterminate, value, "TaskIndeterminate");
		}
	}

	public string TaskElapsed
	{
		get
		{
			return _taskElapsed;
		}
		private set
		{
			Set(ref _taskElapsed, value, "TaskElapsed");
		}
	}

	public bool CanCancel
	{
		get
		{
			return _canCancel;
		}
		private set
		{
			Set(ref _canCancel, value, "CanCancel");
		}
	}

	public bool ResultVisible
	{
		get
		{
			return _resultVisible;
		}
		private set
		{
			Set(ref _resultVisible, value, "ResultVisible");
		}
	}

	public string ResultKind
	{
		get
		{
			return _resultKind;
		}
		private set
		{
			Set(ref _resultKind, value, "ResultKind");
		}
	}

	public string ResultTitle
	{
		get
		{
			return _resultTitle;
		}
		private set
		{
			Set(ref _resultTitle, value, "ResultTitle");
		}
	}

	public string ResultMessage
	{
		get
		{
			return _resultMessage;
		}
		private set
		{
			Set(ref _resultMessage, value, "ResultMessage");
		}
	}

	public string? ResultPath
	{
		get
		{
			return _resultPath;
		}
		private set
		{
			if (Set(ref _resultPath, value, "ResultPath"))
			{
				OnPropertyChanged("HasResultPath");
			}
		}
	}

	public bool HasResultPath => !string.IsNullOrEmpty(_resultPath);

	public bool ShowLogPanel
	{
		get
		{
			return _showLogPanel;
		}
		set
		{
			Set(ref _showLogPanel, value, "ShowLogPanel");
		}
	}

	public ICommand CancelCommand { get; }

	public ICommand CloseResultCommand { get; }

	public ICommand OpenResultPathCommand { get; }

	public ICommand ToggleLogPanelCommand { get; }

	public ICommand ClearLiveLogCommand { get; }

	public ICommand OpenLogFolderCommand { get; }

	public ICommand GoToRecoveryCommand { get; }

	public ICommand RestoreLabCommand { get; }

	public ICommand ChangeTechnicianCommand { get; }

	public MainViewModel(AppServices services)
	{
		//IL_009d: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b4: Expected Obj, but got Unknown
		Services = services;
		IsAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
		_elapsedTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(1L)
		};
		_elapsedTimer.Tick += (object? _, EventArgs _) =>
		{
			TaskElapsed = FormatElapsed(_stopwatch.Elapsed);
		};
		Services.Logger.EntryWritten += (LogEntry e) =>
		{
			Application current = Application.Current;
			if (current != null)
			{
				((DispatcherObject)current).Dispatcher.InvokeAsync((Action)(() =>
				{
					try
					{
						AddLiveLine(e);
					}
					catch (Exception)
					{
					}
				}));
			}
		};
		Home = new HomeViewModel(this);
		Preparation = new PreparationViewModel(this);
		Maintenance = new MaintenanceViewModel(this);
		Diagnostic = new DiagnosticViewModel(this);
		Score = new ScoreViewModel(this);
		Sensors = new SensorsViewModel(this);
		Tests = new TestsViewModel(this);
		Recovery = new RecoveryViewModel(this);
		Personalization = new ActionsPageViewModel(this, AppPage.Personnalisation, "Personnalisation", "Réglages de confort, tous réversibles. L'état actuel est affiché sur chaque carte.");
		Logs = new LogsViewModel(this);
		Settings = new SettingsViewModel(this);
		_currentPage = Home;
		CancelCommand = new RelayCommand(() =>
		{
			_cts?.Cancel();
			CanCancel = false;
			TaskStep = "Arrêt demandé : fin de l'étape en cours…";
		}, () => IsBusy && CanCancel);
		CloseResultCommand = new RelayCommand(() =>
		{
			ResultVisible = false;
		});
		OpenResultPathCommand = new RelayCommand(() =>
		{
			OpenInExplorer(ResultPath);
		}, () => !string.IsNullOrEmpty(ResultPath));
		ToggleLogPanelCommand = new RelayCommand(() =>
		{
			ShowLogPanel = !ShowLogPanel;
		});
		ClearLiveLogCommand = new RelayCommand(() =>
		{
			LiveLog.Clear();
		});
		OpenLogFolderCommand = new RelayCommand(() =>
		{
			OpenInExplorer(Services.Paths.LogsDir);
		});
		GoToRecoveryCommand = new RelayCommand(() =>
		{
			CurrentPageKey = "recuperation";
		});
		RestoreLabCommand = new AsyncCommand(() => RunActionAsync(Card("mode-labo-desactiver"), undo: false, null), () => !IsBusy);
		ChangeTechnicianCommand = new RelayCommand(ChangeTechnician, () => !IsBusy);
	}

	private async Task OnPageShownAsync()
	{
		_ = 5;
		try
		{
			object currentPage = CurrentPage;
			if (!(currentPage is ActionsPageViewModel actionsPageViewModel))
			{
				if (!(currentPage is PreparationViewModel preparationViewModel))
				{
					if (!(currentPage is MaintenanceViewModel maintenanceViewModel))
					{
						if (!(currentPage is DiagnosticViewModel diagnosticViewModel))
						{
							if (!(currentPage is ScoreViewModel scoreViewModel))
							{
								if (!(currentPage is SensorsViewModel sensorsViewModel))
								{
									if (!(currentPage is TestsViewModel testsViewModel))
									{
										if (!(currentPage is RecoveryViewModel recoveryViewModel))
										{
											if (!(currentPage is LogsViewModel logsViewModel))
											{
												if (currentPage is HomeViewModel homeViewModel)
												{
													homeViewModel.RefreshRecent();
												}
											}
											else
											{
												logsViewModel.Refresh();
											}
										}
										else
										{
											await recoveryViewModel.RefreshAsync();
										}
									}
									else
									{
										testsViewModel.Refresh();
									}
								}
								else
								{
									await sensorsViewModel.StartAsync();
								}
							}
							else
							{
								scoreViewModel.Refresh();
							}
						}
						else
						{
							await diagnosticViewModel.RefreshAsync();
						}
					}
					else
					{
						await maintenanceViewModel.RefreshAsync();
					}
				}
				else
				{
					await preparationViewModel.RefreshStatesAsync();
				}
			}
			else
			{
				await actionsPageViewModel.RefreshStatesAsync();
			}
		}
		catch (Exception ex)
		{
			Services.Logger.Write(LogLevel.Warn, "AtelierPC", "Actualisation de la page impossible : " + ex.Message);
		}
	}

	public ActionCardViewModel Card(string id)
	{
		if (!_cards.TryGetValue(id, out ActionCardViewModel value))
		{
			value = new ActionCardViewModel(this, Services.Action(id));
			_cards[id] = value;
		}
		return value;
	}

	public IEnumerable<ActionCardViewModel> CardsFor(AppPage page, params string[] except)
	{
		return from a in Services.Actions
			where a.Page == page && !a.HiddenFromCards && !except.Contains(a.Id)
			select Card(a.Id);
	}

	public void NotifySimulationChanged()
	{
		OnPropertyChanged("IsSimulation");
		Home.RebuildWarnings();
	}

	private void ChangeTechnician()
	{
		TechnicianDialog technicianDialog = DialogService.Show(new TechnicianDialog(Services.Preferences.Technicians, Technician, allowCancel: true));
		if (technicianDialog.ShowDialog() == true && technicianDialog.SelectedName != null)
		{
			SetTechnician(technicianDialog.SelectedName);
		}
	}

	public void SetTechnician(string name)
	{
		Preferences preferences = Services.Preferences;
		if (!preferences.Technicians.Contains(name, StringComparer.OrdinalIgnoreCase))
		{
			preferences.Technicians.Add(name);
		}
		preferences.LastTechnician = name;
		Services.SavePreferences();
		Services.Logger.Technician = name;
		Services.Logger.Write(LogLevel.Info, "AtelierPC", "Technicien : " + name);
		OnPropertyChanged("Technician");
		Settings.RefreshTechnicians();
	}

	public void RefreshLabState()
	{
		LabSnapshot labSnapshot = Services.States.LoadLab(Services.MachineName);
		LabActive = labSnapshot != null;
		LabSince = ((labSnapshot == null) ? null : $"Mode labo actif depuis le {labSnapshot.CreatedAt:dd/MM à HH:mm} ({labSnapshot.Technician})");
	}

	private void AddLiveLine(LogEntry e)
	{
		string kind = e.Level switch
		{
			LogLevel.Ok => "ok", 
			LogLevel.Warn => "warn", 
			LogLevel.Error => "error", 
			LogLevel.Command => "cmd", 
			LogLevel.Output => "muted", 
			LogLevel.Start => "start", 
			LogLevel.End => LogEntry.ParseEndStatus(e.Message) switch
			{
				ActionStatus.Reussi => "ok", 
				ActionStatus.ReussiAvecAvertissements => "warn", 
				ActionStatus.Echec => "error", 
				_ => "muted", 
			}, 
			_ => "text", 
		};
		string text = e.Level switch
		{
			LogLevel.Command => "> " + e.Message, 
			LogLevel.Start => $"▶ {e.Action} ({e.Technician})", 
			LogLevel.End => "■ " + e.Action + " : " + e.Message, 
			_ => e.Message, 
		};
		LiveLog.Add(new LiveLogLine(e.Time.ToString("HH:mm:ss"), text, kind));
		while (LiveLog.Count > 2000)
		{
			LiveLog.RemoveAt(0);
		}
	}

	public async Task RunActionAsync(ActionCardViewModel card, bool undo, object? parameter)
	{
		if (IsBusy || Services.Runner.IsBusy)
		{
			return;
		}
		ActionDefinition def = card.Definition;
		ActionInputs inputs;
		if (undo)
		{
			inputs = new ActionInputs();
		}
		else
		{
			switch (def.Input)
			{
			case ActionInputKind.Office:
			{
				string setupPath = Services.Paths.Resolve(Services.Settings.Office.SetupPath);
				OfficeDialog officeDialog = DialogService.Show(new OfficeDialog(Services.Settings.Office, setupPath));
				if (officeDialog.ShowDialog() != true || officeDialog.Request == null)
				{
					return;
				}
				inputs = new ActionInputs
				{
					Office = officeDialog.Request
				};
				break;
			}
			case ActionInputKind.Disk:
				if (!(parameter is int value))
				{
					return;
				}
				inputs = new ActionInputs
				{
					DiskNumber = value
				};
				break;
			case ActionInputKind.FolderPair:
			{
				ActionInputs actionInputs = parameter as ActionInputs;
				string text = DiskActions.ValidateRescue(actionInputs?.SourceFolder, actionInputs?.DestinationFolder);
				if ((object)actionInputs == null || text != null)
				{
					DialogService.Inform("Sauvetage de données", text ?? "Choisissez le dossier à sauver et la destination.", DialogKind.Warning);
					return;
				}
				inputs = actionInputs;
				break;
			}
			case ActionInputKind.SoftwareSelection:
			{
				IReadOnlyList<SoftwareItem> readOnlyList = parameter as IReadOnlyList<SoftwareItem>;
				if (readOnlyList != null && readOnlyList.Count == 0)
				{
					DialogService.Inform("Aucun logiciel coché", "Cochez au moins un logiciel à installer.");
					return;
				}
				inputs = new ActionInputs
				{
					Software = readOnlyList
				};
				break;
			}
			default:
				inputs = (parameter as ActionInputs) ?? new ActionInputs();
				break;
			}
		}
		if (!undo && def.Id == "diagnostic-complet")
		{
			try
			{
				if (await Services.Sensors.EnsureOpenAsync())
				{
					await Task.Run(() => Services.Sensors.Read());
					inputs = inputs with
					{
						CpuTemperatureC = Services.Sensors.CpuTemperature,
						GpuTemperatureC = Services.Sensors.GpuTemperature
					};
				}
			}
			catch (Exception ex)
			{
				Services.Logger.Write(LogLevel.Warn, "Capteurs", "Températures non lues : " + ex.Message);
			}
		}
		string text2;
		if (undo)
		{
			text2 = def.UndoConfirmation;
		}
		else
		{
			text2 = ((def.Input == ActionInputKind.Office) ? null : def.Confirmation);
		}
		if (!undo && text2 == null && def.Risk == RiskLevel.Sensible)
		{
			text2 = "Cette action est sensible. Continuer ?";
		}
		if (text2 != null)
		{
			DialogKind kind = ((def.Risk != RiskLevel.Sensible) ? DialogKind.Warning : DialogKind.Danger);
			string confirmText = (undo ? def.UndoLabel : def.RunLabel);
			if (IsSimulation)
			{
				text2 += "\n\nMode simulation actif : aucune modification ne sera réellement faite.";
			}
			if (!DialogService.Confirm(undo ? (def.Title + " : " + def.UndoLabel) : def.Title, text2, confirmText, kind))
			{
				return;
			}
		}
		if (!undo && def.NeedsInternet && !NetworkInterface.GetIsNetworkAvailable() && !DialogService.Confirm("Pas de réseau détecté", "Cette action a besoin d'Internet et aucune connexion réseau n'est active. Lancer quand même ?", "Lancer quand même"))
		{
			return;
		}
		ResultVisible = false;
		IsBusy = true;
		card.IsRunning = true;
		ShowLogPanel = true;
		TaskTitle = (undo ? (def.Title + " : " + def.UndoLabel) : def.Title);
		TaskStep = "Démarrage…";
		TaskPercent = 0.0;
		TaskIndeterminate = true;
		CanCancel = !undo && def.Cancellable;
		TaskElapsed = "00:00";
		_stopwatch.Restart();
		_elapsedTimer.Start();
		_cts = new CancellationTokenSource();
		Progress<ProgressInfo> progress = new Progress<ProgressInfo>((ProgressInfo p) =>
		{
			if (!string.IsNullOrWhiteSpace(p.Step))
			{
				TaskStep = p.Step;
			}
			double? percent = p.Percent;
			if (percent.HasValue)
			{
				double valueOrDefault = percent.GetValueOrDefault();
				TaskPercent = valueOrDefault;
				TaskIndeterminate = false;
			}
		});
		ActionResult actionResult;
		try
		{
			actionResult = await Services.Runner.RunAsync(def, undo, inputs, progress, _cts.Token);
		}
		finally
		{
			_elapsedTimer.Stop();
			_stopwatch.Stop();
			_cts.Dispose();
			_cts = null;
			card.IsRunning = false;
			IsBusy = false;
			CanCancel = false;
		}
		card.SetResult(actionResult);
		ShowResult(TaskTitle, actionResult);
		object data = actionResult.Data;
		if (!(data is IReadOnlyList<RecoveryKeyInfo> readOnlyList2))
		{
			if (!(data is DiagnosticOutcome o))
			{
				if (!(data is UpgradeCheck upgradeCheck))
				{
					goto IL_069d;
				}
				DialogService.Show(new ChecksDialog("Compatibilité et version de Windows", actionResult.Message + "\n\n" + upgradeCheck.Path, upgradeCheck.Checks)).ShowDialog();
			}
			else
			{
				Diagnostic.SetOutcome(o, actionResult.OutputPath);
				Score.Refresh();
				Home.RefreshScore();
			}
		}
		else
		{
			if (readOnlyList2.Count <= 0)
			{
				goto IL_069d;
			}
			string title = ((def.Id == "cle-windows-bios") ? "Clé Windows du BIOS" : null);
			DialogService.Show(new SecretsDialog(readOnlyList2, title)).ShowDialog();
		}
		goto IL_0762;
		IL_0762:
		if (actionResult.RebootRequired && !IsSimulation && actionResult.Status != ActionStatus.Annule)
		{
			AskRestart();
		}
		await RefreshAfterActionAsync();
		return;
		IL_069d:
		if (data is IReadOnlyList<DiskHealthEntry> smart)
		{
			Recovery.SetSmart(smart);
		}
		goto IL_0762;
	}

	private void ShowResult(string title, ActionResult r)
	{
		ResultKind = r.Status switch
		{
			ActionStatus.Reussi => "ok", 
			ActionStatus.ReussiAvecAvertissements => "warn", 
			ActionStatus.Echec => "error", 
			_ => "muted", 
		};
		ResultTitle = title + " : " + LogEntry.StatusLabel(r.Status);
		ResultMessage = r.Message + (r.RebootRequired ? " Un redémarrage est nécessaire." : string.Empty);
		ResultPath = r.OutputPath;
		ResultVisible = true;
		CommandManager.InvalidateRequerySuggested();
	}

	private void AskRestart()
	{
		if (!DialogService.Confirm("Redémarrage nécessaire", "Un redémarrage est nécessaire pour terminer. Redémarrer le poste dans 30 secondes ?\n\nAnnulation possible avec la commande « shutdown /a ».", "Redémarrer"))
		{
			return;
		}
		try
		{
			ProcessStartInfo processStartInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"))
			{
				UseShellExecute = false,
				CreateNoWindow = true
			};
			string[] array = new string[5] { "/r", "/t", "30", "/c", "AtelierPC : redémarrage demandé par le technicien." };
			foreach (string item in array)
			{
				processStartInfo.ArgumentList.Add(item);
			}
			Process.Start(processStartInfo)?.Dispose();
			Services.Logger.Write(LogLevel.Warn, "AtelierPC", "Redémarrage du poste programmé dans 30 secondes.");
		}
		catch (Exception ex)
		{
			DialogService.Inform("Redémarrage impossible", ex.Message, DialogKind.Error);
		}
	}

	private async Task RefreshAfterActionAsync()
	{
		RefreshLabState();
		Home.RefreshRecent();
		object currentPage = CurrentPage;
		if (!(currentPage is ActionsPageViewModel actionsPageViewModel))
		{
			if (!(currentPage is RecoveryViewModel recoveryViewModel))
			{
				if (!(currentPage is PreparationViewModel preparationViewModel))
				{
					if (!(currentPage is MaintenanceViewModel { Cards: var cards }))
					{
						if (!(currentPage is DiagnosticViewModel diagnosticViewModel))
						{
							if (!(currentPage is TestsViewModel testsViewModel))
							{
								if (!(currentPage is ScoreViewModel scoreViewModel))
								{
									if (currentPage is LogsViewModel logsViewModel)
									{
										logsViewModel.Refresh();
									}
								}
								else
								{
									scoreViewModel.Refresh();
								}
							}
							else
							{
								testsViewModel.Refresh();
							}
						}
						else
						{
							await diagnosticViewModel.RefreshAsync();
						}
					}
					else
					{
						await Task.WhenAll(cards.Select((ActionCardViewModel c) => c.RefreshStateAsync()));
					}
				}
				else
				{
					await preparationViewModel.RefreshStatesAsync();
				}
			}
			else
			{
				await recoveryViewModel.RefreshAsync();
			}
		}
		else
		{
			await actionsPageViewModel.RefreshStatesAsync();
		}
	}

	public async Task StartAsync()
	{
		AppLogger logger = Services.Logger;
		logger.Write(LogLevel.Info, "AtelierPC", $"Démarrage de {AppVersion} sur {MachineName} - technicien {Technician}.");
		logger.Write(LogLevel.Info, "AtelierPC", "Clé : " + Services.Paths.Root + " - données : " + Services.Paths.DataRoot);
		if (IsSimulation)
		{
			logger.Write(LogLevel.Warn, "AtelierPC", "MODE SIMULATION : aucune modification ne sera faite.");
		}
		if (!IsAdmin)
		{
			logger.Write(LogLevel.Warn, "AtelierPC", "Droits administrateur absents : la plupart des actions échoueront.");
		}
		foreach (string startupWarning in Services.StartupWarnings)
		{
			logger.Write(LogLevel.Warn, "AtelierPC", startupWarning);
		}
		RefreshLabState();
		if (LabActive)
		{
			logger.Write(LogLevel.Warn, "AtelierPC", LabSince ?? "Mode labo actif.");
		}
		await Home.LoadAsync();
	}

	public bool ConfirmClose()
	{
		if (IsBusy && !DialogService.Confirm("Action en cours", "« " + TaskTitle + " » est en cours. Quitter maintenant peut laisser une opération inachevée sur ce poste. Quitter quand même ?", "Quitter", DialogKind.Danger))
		{
			return false;
		}
		if (LabActive && !DialogService.Confirm("Mode labo toujours actif", "Le mode labo est encore actif sur ce poste (montage automatique désactivé, TRIM désactivé…). Pensez à revenir à l'état d'origine avant de rendre le poste. Quitter quand même ?", "Quitter"))
		{
			return false;
		}
		Services.Logger.Write(LogLevel.Info, "AtelierPC", "Fermeture.");
		return true;
	}

	public static void OpenInExplorer(string? path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return;
		}
		try
		{
			if (File.Exists(path))
			{
				Process.Start(new ProcessStartInfo("explorer.exe")
				{
					ArgumentList = { "/select,", path },
					UseShellExecute = false
				})?.Dispose();
			}
			else
			{
				Directory.CreateDirectory(path);
				Process.Start(new ProcessStartInfo("explorer.exe")
				{
					ArgumentList = { path },
					UseShellExecute = false
				})?.Dispose();
			}
		}
		catch (Exception ex)
		{
			DialogService.Inform("Ouverture impossible", ex.Message, DialogKind.Error);
		}
	}

	private static string FormatElapsed(TimeSpan t)
	{
		if (t.TotalHours >= 1.0)
		{
			return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
		}
		return $"{t.Minutes:00}:{t.Seconds:00}";
	}
}
