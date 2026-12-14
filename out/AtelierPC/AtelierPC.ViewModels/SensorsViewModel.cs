using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Threading;
using AtelierPC.Core.Logging;
using AtelierPC.Dialogs;
using AtelierPC.Services;

namespace AtelierPC.ViewModels;

public sealed class SensorsViewModel : ObservableObject
{
	private readonly MainViewModel _main;

	private readonly DispatcherTimer _timer;

	private readonly Dictionary<string, SensorLine> _lines = new Dictionary<string, SensorLine>();

	private bool _reading;

	private string _status = "Ouverture des capteurs…";

	private bool _cpuTempMissing;

	public ObservableCollection<SensorGroup> Groups { get; } = new ObservableCollection<SensorGroup>();

	public ICommand InstallPawnIoCommand { get; }

	public ICommand RetryCommand { get; }

	public string Status
	{
		get
		{
			return _status;
		}
		private set
		{
			Set(ref _status, value, "Status");
		}
	}

	public bool CpuTempMissing
	{
		get
		{
			return _cpuTempMissing;
		}
		private set
		{
			Set(ref _cpuTempMissing, value, "CpuTempMissing");
		}
	}

	public bool PawnIoInstalled => SensorService.PawnIoInstalled;

	public string PawnIoText
	{
		get
		{
			if (!PawnIoInstalled)
			{
				return "Les températures du processeur demandent le pilote PawnIO (gratuit, signé par Microsoft, utilisé par LibreHardwareMonitor). AtelierPC ne l'installe jamais sans votre accord ; il se désinstalle depuis Paramètres › Applications.";
			}
			return "Le pilote PawnIO est installé mais ne renvoie pas de température : redémarrez le PC, ou ce processeur n'est pas pris en charge.";
		}
	}

	public SensorsViewModel(MainViewModel main)
	{
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		//IL_0046: Expected Obj, but got Unknown
		_main = main;
		_timer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(1L)
		};
		_timer.Tick += async (object? _, EventArgs _) =>
		{
			await TickAsync();
		};
		InstallPawnIoCommand = new RelayCommand(InstallPawnIo);
		RetryCommand = new AsyncCommand(async () =>
		{
			_main.Services.Sensors.Reset();
			Groups.Clear();
			_lines.Clear();
			await StartAsync();
		});
	}

	public async Task StartAsync()
	{
		Status = "Ouverture des capteurs…";
		if (!(await _main.Services.Sensors.EnsureOpenAsync()))
		{
			Status = _main.Services.Sensors.Error ?? "Capteurs indisponibles.";
			return;
		}
		await TickAsync();
		_timer.Start();
	}

	public void Stop()
	{
		_timer.Stop();
	}

	private async Task TickAsync()
	{
		if (_reading)
		{
			return;
		}
		_reading = true;
		try
		{
			IReadOnlyList<SensorSample> readOnlyList = await Task.Run(() => _main.Services.Sensors.Read());
			Apply(readOnlyList);
			Status = $"Relevé toutes les secondes · {readOnlyList.Count} capteurs · {DateTime.Now:HH:mm:ss}";
			CpuTempMissing = !_main.Services.Sensors.CpuTemperature.HasValue && readOnlyList.Any((SensorSample s) => s.HardwareKind == "cpu");
			OnPropertyChanged("PawnIoInstalled");
			OnPropertyChanged("PawnIoText");
		}
		catch (Exception ex)
		{
			Status = "Lecture des capteurs interrompue : " + ex.Message;
			_timer.Stop();
		}
		finally
		{
			_reading = false;
		}
	}

	private void Apply(IReadOnlyList<SensorSample> samples)
	{
		using IEnumerator<SensorSample> enumerator = samples.GetEnumerator();
		SensorLine sensorLine;
		string kind;
		for (; enumerator.MoveNext(); sensorLine.Kind = kind)
		{
			SensorSample s = enumerator.Current;
			if (!_lines.TryGetValue(s.Id, out SensorLine value))
			{
				SensorGroup sensorGroup = Groups.FirstOrDefault((SensorGroup g) => g.Title == s.Hardware);
				if (sensorGroup == null)
				{
					sensorGroup = new SensorGroup(s.Hardware, s.HardwareKind);
					int num;
					for (num = 0; num < Groups.Count && Order(Groups[num].Kind) <= Order(s.HardwareKind); num++)
					{
					}
					Groups.Insert(num, sensorGroup);
				}
				string title = SensorService.TypeLabel(s.Type);
				SensorSection sensorSection = sensorGroup.Sections.FirstOrDefault((SensorSection x) => x.Title == title);
				if (sensorSection == null)
				{
					sensorGroup.Sections.Add(sensorSection = new SensorSection(title));
				}
				value = new SensorLine(s.Name, s.Type);
				sensorSection.Lines.Add(value);
				_lines[s.Id] = value;
			}
			value.Value = SensorService.Format(s.Type, s.Value);
			value.Range = ((!s.Min.HasValue && !s.Max.HasValue) ? string.Empty : (SensorService.Format(s.Type, s.Min) + " → " + SensorService.Format(s.Type, s.Max)));
			sensorLine = value;
			if (s.Type == "Temperature")
			{
				float? value2 = s.Value;
				if (value2.HasValue)
				{
					float valueOrDefault = value2.GetValueOrDefault();
					if (valueOrDefault >= 90f)
					{
						kind = "error";
					}
					else
					{
						kind = ((valueOrDefault >= 80f) ? "warn" : "text");
					}
					continue;
				}
			}
			kind = "text";
		}
	}

	private static int Order(string kind)
	{
		return kind switch
		{
			"cpu" => 0, 
			"gpu" => 1, 
			"ram" => 2, 
			"board" => 3, 
			_ => 4, 
		};
	}

	private void InstallPawnIo()
	{
		string text = Path.Combine(_main.Services.Paths.Root, "Outils", "PawnIO", "PawnIO_setup.exe");
		if (File.Exists(text))
		{
			if (DialogService.Confirm("Installer le pilote PawnIO", "PawnIO est un pilote qui permet de lire les températures et fréquences du processeur. Il reste installé sur ce PC jusqu'à sa désinstallation (Paramètres › Applications › PawnIO).\n\nLancer son installation ?", "Installer"))
			{
				try
				{
					Process.Start(new ProcessStartInfo(text)
					{
						UseShellExecute = true
					})?.Dispose();
					_main.Services.Logger.Write(LogLevel.Warn, "Capteurs", "Installation du pilote PawnIO lancée par le technicien.");
					DialogService.Inform("PawnIO", "Une fois l'installation terminée, cliquez sur « Relire les capteurs ».");
				}
				catch (Exception ex)
				{
					DialogService.Inform("Installation impossible", ex.Message, DialogKind.Error);
				}
			}
		}
		else if (DialogService.Confirm("PawnIO absent de la clé", "L'installateur n'est pas sur la clé (" + text + ").\n\nOuvrir le site officiel pawnio.eu pour le télécharger ?", "Ouvrir le site"))
		{
			try
			{
				Process.Start(new ProcessStartInfo("https://pawnio.eu")
				{
					UseShellExecute = true
				})?.Dispose();
			}
			catch (Exception ex2)
			{
				DialogService.Inform("Ouverture impossible", ex2.Message, DialogKind.Error);
			}
		}
	}
}
