using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AtelierPC.Core.Actions;
using AtelierPC.Core.Bench;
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
using AtelierPC.Views;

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

	private ToolboxView? _toolsView;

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

	private string _stressResult = "Aucun contrôle lancé.";

	private PointCollection _curve = new PointCollection();

	private bool _testing;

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

	public ReportSession Reports { get; }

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
					"outils" => _toolsView ?? (_toolsView = new ToolboxView(this)), 
					"rapports" => Reports, 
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

	public string StressResult
	{
		get
		{
			return _stressResult;
		}
		private set
		{
			Set(ref _stressResult, value, "StressResult");
		}
	}

	public PointCollection Curve
	{
		get
		{
			return _curve;
		}
		private set
		{
			Set(ref _curve, value, "Curve");
		}
	}

	public MainViewModel(AppServices services)
	{
		//IL_00b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ca: Expected Obj, but got Unknown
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
		Personalization = new ActionsPageViewModel(this, AppPage.Personnalisation, "Personnalisation", "Applications Windows, confidentialité et réglages du bureau. Les désinstallations demandent confirmation.");
		Reports = new ReportSession(this);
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
		LiveLog.Add(new LiveLogLine(e.Time.ToString("HH:mm:ss"), text, kind, e.Action));
		ReportSession reports = Reports;
		ObservableCollection<LiveLogLine> liveLog = LiveLog;
		reports.Add(e, liveLog[liveLog.Count - 1]);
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
			WorkshopRequest workshop = inputs.Workshop;
			if ((object)workshop != null)
			{
				text2 = text2 + "\n\n" + workshop.Summary;
			}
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
					goto IL_06c1;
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
				goto IL_06c1;
			}
			string title = ((def.Id == "cle-windows-bios") ? "Clé Windows du BIOS" : null);
			DialogService.Show(new SecretsDialog(readOnlyList2, title)).ShowDialog();
		}
		goto IL_0786;
		IL_0786:
		if (actionResult.RebootRequired && !IsSimulation && actionResult.Status != ActionStatus.Annule)
		{
			AskRestart();
		}
		await RefreshAfterActionAsync();
		return;
		IL_06c1:
		if (data is IReadOnlyList<DiskHealthEntry> smart)
		{
			Recovery.SetSmart(smart);
		}
		goto IL_0786;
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
		if (_testing)
		{
			_cts?.Cancel();
			return false;
		}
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

	[DllImport("kernel32.dll")]
	private static extern bool GlobalMemoryStatusEx([In][Out] ulong[] data);

	[DllImport("kernel32.dll")]
	private static extern nint GetCurrentThread();

	[DllImport("kernel32.dll")]
	private static extern nuint SetThreadAffinityMask(nint thread, nuint mask);

	public static (long Total, long Free) PhysicalMemory()
	{
		ulong[] array = new ulong[8] { 64uL, 0uL, 0uL, 0uL, 0uL, 0uL, 0uL, 0uL };
		if (!GlobalMemoryStatusEx(array))
		{
			throw new IOException("RAM non disponible");
		}
		return (Total: (long)(array[1] >> 20), Free: (long)(array[2] >> 20));
	}

	public async Task Stress(StressPlan p)
	{
		CancellationTokenSource cancel;
		CancellationToken token;
		List<Task> jobs;
		string problem;
		if (IsBusy || IsSimulation || Services.Runner.IsBusy)
		{
			StressResult = "Poste occupé ou simulation active.";
		}
		else
		{
			if (MessageBox.Show("Charge intensive. Vérifiez refroidissement, alimentation et sauvegardes. Évitez les lectures soutenues sur un disque suspect. Seules les températures disponibles sont surveillées. Continuer ?", "Stabilité", MessageBoxButton.YesNo, MessageBoxImage.Exclamation, MessageBoxResult.No) != MessageBoxResult.Yes)
			{
				return;
			}
			MainViewModel mainViewModel = this;
			MainViewModel mainViewModel2 = this;
			MainViewModel mainViewModel3 = this;
			bool flag = (TaskIndeterminate = true);
			bool testing = (mainViewModel3.CanCancel = flag);
			mainViewModel.IsBusy = (mainViewModel2._testing = testing);
			TaskTitle = "Stabilité";
			TaskStep = "Contrôle des capteurs";
			TaskPercent = 0.0;
			StressResult = TaskStep;
			Curve = new PointCollection();
			_stopwatch.Restart();
			_elapsedTimer.Start();
			cancel = (_cts = new CancellationTokenSource());
			try
			{
				token = cancel.Token;
				Stability state = new Stability
				{
					Ceiling = Math.Min(15, p.Load)
				};
				jobs = new List<Task>();
				problem = "";
				string last = "";
				string path = "";
				bool finished = false;
				AppLogger log = Services.Logger;
				Stopwatch watch = new Stopwatch();
				Queue<double> temperatures = new Queue<double>();
				int count = 0;
				double min = 150.0;
				double max = 0.0;
				double sum = 0.0;
				double peakClock = 0.0;
				string config = JsonSerializer.Serialize(p);
				log.Write(LogLevel.Start, TaskTitle, config);
				EventLogWatcher events = null;
				try
				{
					_ = 4;
					try
					{
						(long Total, long Free) mem = PhysicalMemory();
						int amount = (p.Ram ? Stability.MemoryMiB(mem.Free, p.Amount) : 0);
						int workers = (p.Cpu ? ((p.Core >= 0) ? 1 : Environment.ProcessorCount) : 0);
						path = Path.Combine(Services.Paths.ReportFolder(MachineName, DateTime.Now), $"Stabilite_{DateTime.Now:HHmmss_fff}.partial");
						await File.WriteAllTextAsync(path, $"{DateTime.Now:s} · {MachineName} · {System?.SerialNumber} · {Technician}\n{config}\n");
						log.Write(LogLevel.Info, TaskTitle, config);
						try
						{
							events = new EventLogWatcher(new EventLogQuery("System", PathType.LogName, "*[System[Provider[@Name='Microsoft-Windows-WHEA-Logger'] or (Provider[@Name='Display'] and EventID=4101)]]"));
							events.EventRecordWritten += (object? _, EventRecordWrittenEventArgs a) =>
							{
								using EventRecord eventRecord = a.EventRecord;
								if (!token.IsCancellationRequested)
								{
									Fail((eventRecord == null) ? "Surveillance système interrompue" : $"Événement {eventRecord.ProviderName} {eventRecord.Id}");
								}
							};
							events.Enabled = true;
						}
						catch (Exception ex)
						{
							log.Write(LogLevel.Warn, TaskTitle, "WHEA non disponible · " + ex.Message);
						}
						SensorService sensors = Services.Sensors;
						if (!(await sensors.EnsureOpenAsync().WaitAsync(TimeSpan.FromSeconds(20L), token)))
						{
							throw new IOException("Capteurs indisponibles.");
						}
						HashSet<string> required = new HashSet<string>();
						if (p.Cpu || p.Ram)
						{
							required.Add("cpu");
						}
						string sharedId = null;
						string directId = null;
						bool started = false;
						while (!token.IsCancellationRequested)
						{
							IReadOnlyList<SensorSample> source = await Task.Run((Func<IReadOnlyList<SensorSample>>)sensors.Read).WaitAsync(TimeSpan.FromSeconds(5L), token);
							List<SensorSample> source2 = source.Where((SensorSample s) =>
							{
								int num4;
								if (s.Type == "Temperature" && ThermalGuard.Absolute(s.Name))
								{
									float? value4 = s.Value;
									if (value4.HasValue)
									{
										float valueOrDefault3 = value4.GetValueOrDefault();
										if (valueOrDefault3 > 0f)
										{
											num4 = ((valueOrDefault3 < 150f) ? 1 : 0);
											goto IL_004d;
										}
									}
									num4 = 0;
								}
								else
								{
									num4 = 0;
								}
								goto IL_004d;
								IL_004d:
								bool flag6 = (byte)num4 != 0;
								if (flag6)
								{
									bool flag7;
									switch (s.HardwareKind)
									{
									case "cpu":
									case "gpu":
									case "ram":
										flag7 = true;
										break;
									default:
										flag7 = false;
										break;
									}
									flag6 = flag7;
								}
								return flag6;
							}).ToList();
							if (p.Gpu != null)
							{
								SensorSample sensorSample = source2.FirstOrDefault((SensorSample t) => t.HardwareKind == "gpu" && t.Hardware.Trim().Equals(p.Gpu.Label, StringComparison.OrdinalIgnoreCase));
								SensorSample sensorSample2 = source2.FirstOrDefault((SensorSample t) => t.HardwareKind == "cpu" && ThermalGuard.IrisPackage(p.Gpu.Label, t.Hardware, t.Name));
								if (!started)
								{
									if (sensorSample != null)
									{
										directId = sensorSample.Id;
									}
									else
									{
										if (!(sensorSample2 != null) || !source.Any((SensorSample t) => t.HardwareKind == "gpu" && t.Hardware.Trim() == p.Gpu.Label && t.Value.HasValue))
										{
											throw new IOException("Température GPU non disponible. Décochez GPU et tampon GPU pour tester les autres composants.");
										}
										sharedId = sensorSample2.Id;
										log.Write(LogLevel.Warn, TaskTitle, "Iris Xe intégrée · température GPU non disponible, surveillance du boîtier CPU partagé.");
									}
								}
								if (directId != null && !source2.Any((SensorSample t) => t.Id == directId))
								{
									throw new IOException("Perte de la sonde GPU.");
								}
								if (sharedId != null && (sensorSample2?.Id != sharedId || !source.Any((SensorSample t) => t.HardwareKind == "gpu" && t.Hardware.Trim() == p.Gpu.Label && t.Value.HasValue)))
								{
									throw new IOException("Perte du capteur du boîtier ou de la communication Iris Xe.");
								}
							}
							foreach (string kind in required)
							{
								if (!source2.Any((SensorSample t) => t.HardwareKind == kind))
								{
									throw new IOException("Température " + kind + " non disponible. Charge bloquée.");
								}
							}
							if (source2.Any((SensorSample t) => t.HardwareKind == "ram"))
							{
								required.Add("ram");
							}
							double? num = ((IEnumerable<SensorSample>)source2).Select((Func<SensorSample, double?>)((SensorSample t) => t.Value)).Max();
							if (num >= (double)p.Limit)
							{
								SensorSample sensorSample3 = source2.MaxBy((SensorSample t) => t.Value);
								throw new IOException($"Arrêt thermique préventif · {sensorSample3.Hardware} {sensorSample3.Name} à {num:F1} °C (seuil {p.Limit} °C). Laissez refroidir et vérifiez la ventilation.");
							}
							if (num.HasValue)
							{
								double valueOrDefault = num.GetValueOrDefault();
								state.Ceiling = ThermalGuard.Adjust(state.Ceiling, p.Load, valueOrDefault, p.Limit);
							}
							string value = ((sharedId != null) ? ("Iris Xe · température GPU non disponible · boîtier CPU partagé " + source2.First((SensorSample t) => t.Id == sharedId).Value + " °C\n") : "") + $"Charge régulée {state.Ceiling} % (cible {p.Load} %) · seuil {p.Limit} °C";
							token.ThrowIfCancellationRequested();
							if (!started)
							{
								started = true;
								watch.Start();
								if (p.Minutes > 0)
								{
									cancel.CancelAfter(TimeSpan.FromMinutes(p.Minutes));
								}
								if (p.Ram)
								{
									Start(() =>
									{
										state.Memory(amount, p.Passes, p.Load, p.Patterns, p.Stop, token);
									});
								}
								if (p.Gpu != null)
								{
									Start(() =>
									{
										VerifiedGpu.Run(p.Gpu, p.Video, state, token);
									});
								}
								if (p.ReadFile != null)
								{
									Start(() =>
									{
										using FileStream fileStream = File.Open(p.ReadFile, FileMode.Open, FileAccess.Read, FileShare.Read);
										byte[] array2 = new byte[1048576];
										if (fileStream.Length == 0L)
										{
											throw new IOException("Fichier vide.");
										}
										while (!token.IsCancellationRequested)
										{
											if (fileStream.Read(array2) == 0)
											{
												fileStream.Position = 0L;
											}
										}
									});
								}
								for (int num2 = 0; num2 < workers; num2++)
								{
									Start(() =>
									{
										if (p.Core >= 0 && SetThreadAffinityMask(GetCurrentThread(), (nuint)((nint)1 << p.Core)) == 0)
										{
											throw new IOException("Affinité CPU impossible.");
										}
										state.Cpu(p.Load, token);
									});
								}
							}
							if (num.HasValue)
							{
								double valueOrDefault2 = num.GetValueOrDefault();
								min = Math.Min(min, valueOrDefault2);
								max = Math.Max(max, valueOrDefault2);
								sum += valueOrDefault2;
								count++;
								temperatures.Enqueue(valueOrDefault2);
								if (temperatures.Count > 180)
								{
									temperatures.Dequeue();
								}
								Curve = new PointCollection(((IEnumerable<double>)temperatures).Select((Func<double, int, Point>)((double v, int i) =>
								{
									//IL_000f: Unknown result type (might be due to invalid IL or missing references)
									return new Point((double)(i * 3), 110.0 - v);
								})));
							}
							float? num3 = (from s in source
								where s.Type == "Clock" && s.HardwareKind == "cpu" && s.Value > 0f
								select s.Value).Max();
							peakClock = Math.Max(peakClock, num3.GetValueOrDefault());
							if (p.Minutes > 0)
							{
								TaskIndeterminate = false;
								TaskPercent = Math.Min(100.0, watch.Elapsed.TotalMinutes * 100.0 / (double)p.Minutes);
							}
							string value2 = ((p.Minutes == 0) ? "manuel" : TimeSpan.FromSeconds(Math.Max(0.0, (double)(p.Minutes * 60) - watch.Elapsed.TotalSeconds)).ToString("g"));
							TaskStep = $"{workers} thread(s) CPU · {state.Passes} passe(s) RAM · {state.Frames} cycles GPU · erreurs {state.Errors} · reste {value2}";
							string value3 = ((count == 0) ? "Non disponible" : $"Point le plus chaud · min {min:F1} / moy {sum / (double)count:F1} / max {max:F1} °C");
							last = $"{value}\n{TaskStep}\n{state.Cycles} calculs CPU · fréquence maximale {((peakClock > 0.0) ? (peakClock.ToString("F0") + " MHz") : "Non disponible")}\nRAM totale {mem.Total} · disponible au départ {mem.Free} · cible {amount} · relus {state.CheckedBytes >> 20} Mio · {state.Phase}\n{value3}\n{state.LastError}";
							string[] array = (from s in source.Where((SensorSample s) =>
								{
									bool flag6;
									switch (s.HardwareKind)
									{
									case "cpu":
									case "gpu":
									case "ram":
										flag6 = true;
										break;
									default:
										flag6 = false;
										break;
									}
									bool flag7 = flag6 && s.Value.HasValue;
									if (flag7)
									{
										bool flag8;
										switch (s.Type)
										{
										case "Temperature":
										case "Power":
										case "Clock":
										case "Load":
										case "Fan":
											flag8 = true;
											break;
										default:
											flag8 = false;
											break;
										}
										flag7 = flag8;
									}
									return flag7;
								})
								select $"{s.Hardware} {s.Name} {SensorService.Format(s.Type, s.Value)}").ToArray();
							StressResult = last + "\n" + string.Join(" · ", array.Take(6));
							await File.AppendAllTextAsync(path, $"{watch.Elapsed:g} {last}\n{string.Join(" · ", array)}\n", token).WaitAsync(TimeSpan.FromSeconds(4L), token);
							if (jobs.All((Task j) => j.IsCompleted) && !token.IsCancellationRequested)
							{
								finished = true;
								break;
							}
							await Task.Delay(1000, token);
						}
					}
					catch (OperationCanceledException) when (token.IsCancellationRequested)
					{
					}
					catch (Exception ex3)
					{
						Fail(ex3.Message);
					}
				}
				finally
				{
					cancel.Cancel();
					events?.Dispose();
					await Task.WhenAll(jobs);
					finished |= p.Minutes > 0 && watch.Elapsed.TotalMinutes >= (double)p.Minutes;
					string text = $"{watch.Elapsed:g} · {state.Cycles} calculs CPU · {state.CheckedBytes >> 20} Mio vérifiés · {state.Frames} cycles GPU · {state.Errors} erreur(s) {state.LastError}";
					bool flag4 = (p.Cpu && state.Cycles == 0L) || (p.Gpu != null && state.Frames == 0L) || (p.Ram && state.Passes == 0);
					ActionResult actionResult;
					if (problem.StartsWith("Arrêt thermique"))
					{
						actionResult = ActionResult.Warning(problem + " " + text);
					}
					else if (problem != "" || state.Errors > 0)
					{
						actionResult = ActionResult.Failed(problem + " " + text);
					}
					else
					{
						actionResult = ((!finished | flag4) ? ActionResult.Warning("Partiel · " + text) : ActionResult.Ok("Fin de charge · " + text));
					}
					ShowResult(TaskTitle, actionResult);
					StressResult = actionResult.Message + "\n" + last;
					log.Write(LogLevel.End, TaskTitle, LogEntry.EndMessage(actionResult));
					try
					{
						if (path != "")
						{
							await File.AppendAllTextAsync(path, "\n" + StressResult);
							File.Move(path, Path.ChangeExtension(path, "txt"));
						}
					}
					catch (Exception ex4)
					{
						log.Write(LogLevel.Warn, TaskTitle, ex4.Message);
					}
					_elapsedTimer.Stop();
					_stopwatch.Stop();
					_cts = null;
					MainViewModel mainViewModel4 = this;
					MainViewModel mainViewModel5 = this;
					testing = (CanCancel = false);
					mainViewModel4.IsBusy = (mainViewModel5._testing = testing);
				}
			}
			finally
			{
				if (cancel != null)
				{
					((IDisposable)cancel).Dispose();
				}
			}
		}
		void Fail(string message)
		{
			Interlocked.CompareExchange(ref problem, message, "");
			cancel.Cancel();
		}
		void Start(Action body)
		{
			jobs.Add(Task.Factory.StartNew(() =>
			{
				try
				{
					body();
				}
				catch (OperationCanceledException) when (token.IsCancellationRequested)
				{
				}
				catch (Exception ex6)
				{
					Fail(ex6.Message);
				}
			}, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default));
		}
	}

	public async Task<string> RunTool(string title, string? approval, Func<CancellationToken, Task<string>> work, bool cancellable = true)
	{
		if (IsBusy || Services.Runner.IsBusy)
		{
			return "Une tâche est déjà en cours.";
		}
		if (approval != null)
		{
			if (RunsAsDifferentUser)
			{
				return "Le compte actif diffère du compte Windows affiché. Opération bloquée.";
			}
			if (IsSimulation)
			{
				Services.Logger.Write(LogLevel.Info, title, "Simulation · aucune modification.");
				return "Mode simulation · aucune modification.";
			}
			if (MessageBox.Show(approval, title, MessageBoxButton.YesNo, MessageBoxImage.Exclamation, MessageBoxResult.No) != MessageBoxResult.Yes)
			{
				return "Opération annulée.";
			}
		}
		using CancellationTokenSource source = (_cts = new CancellationTokenSource());
		TaskTitle = title;
		TaskStep = "En cours…";
		TaskPercent = 0.0;
		TaskIndeterminate = true;
		CanCancel = cancellable;
		IsBusy = true;
		ResultVisible = false;
		_elapsedTimer.Start();
		_stopwatch.Restart();
		Services.Logger.Write(LogLevel.Start, title, "Début");
		ActionResult actionResult;
		try
		{
			actionResult = ActionResult.Ok(await work(source.Token));
		}
		catch (OperationCanceledException)
		{
			actionResult = ActionResult.Cancelled();
		}
		catch (Exception ex2)
		{
			actionResult = ActionResult.Failed(ex2.Message);
		}
		finally
		{
			_elapsedTimer.Stop();
			_stopwatch.Stop();
			_cts = null;
			MainViewModel mainViewModel = this;
			bool isBusy = (CanCancel = false);
			mainViewModel.IsBusy = isBusy;
		}
		Services.Logger.Write(LogLevel.End, title, LogEntry.EndMessage(actionResult));
		ShowResult(title, actionResult);
		return actionResult.Message;
	}
}
