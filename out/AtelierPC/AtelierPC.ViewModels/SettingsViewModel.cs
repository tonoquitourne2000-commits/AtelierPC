using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows.Input;
using AtelierPC.Core.Config;
using AtelierPC.Core.Logging;
using AtelierPC.Services;

namespace AtelierPC.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
	private readonly MainViewModel _main;

	private string? _saveMessage;

	private string _saveKind = "ok";

	private string? _targetVersion;

	private string? _targetMessage;

	private ICommand? _saveTarget;

	public ObservableCollection<SoftwareRow> Software { get; } = new ObservableCollection<SoftwareRow>();

	public ObservableCollection<string> Technicians { get; } = new ObservableCollection<string>();

	public ICommand AddSoftwareCommand { get; }

	public ICommand RemoveSoftwareCommand { get; }

	public ICommand SaveSoftwareCommand { get; }

	public ICommand ResetSoftwareCommand { get; }

	public ICommand OpenConfigCommand { get; }

	public ICommand RemoveTechnicianCommand { get; }

	public bool IsDark
	{
		get
		{
			return _main.Services.Preferences.Theme == ThemeChoice.Sombre;
		}
		set
		{
			if (value)
			{
				SetTheme(ThemeChoice.Sombre);
			}
		}
	}

	public bool IsLight
	{
		get
		{
			return _main.Services.Preferences.Theme == ThemeChoice.Clair;
		}
		set
		{
			if (value)
			{
				SetTheme(ThemeChoice.Clair);
			}
		}
	}

	public bool Simulation
	{
		get
		{
			return _main.Services.Preferences.Simulation;
		}
		set
		{
			if (_main.Services.Preferences.Simulation != value)
			{
				_main.Services.Preferences.Simulation = value;
				_main.Services.SavePreferences();
				_main.Services.Logger.Write(LogLevel.Warn, "AtelierPC", value ? "Mode simulation activé." : "Mode simulation désactivé.");
				OnPropertyChanged("Simulation");
				_main.NotifySimulationChanged();
			}
		}
	}

	public string? SaveMessage
	{
		get
		{
			return _saveMessage;
		}
		private set
		{
			if (Set(ref _saveMessage, value, "SaveMessage"))
			{
				OnPropertyChanged("HasSaveMessage");
			}
		}
	}

	public bool HasSaveMessage => !string.IsNullOrEmpty(_saveMessage);

	public string SaveKind
	{
		get
		{
			return _saveKind;
		}
		private set
		{
			Set(ref _saveKind, value, "SaveKind");
		}
	}

	public string TargetVersion
	{
		get
		{
			return _targetVersion ?? (_targetVersion = _main.Services.Settings.Windows.TargetVersion);
		}
		set
		{
			Set(ref _targetVersion, value?.Trim().ToUpperInvariant(), "TargetVersion");
		}
	}

	public string? TargetMessage
	{
		get
		{
			return _targetMessage;
		}
		private set
		{
			if (Set(ref _targetMessage, value, "TargetMessage"))
			{
				OnPropertyChanged("HasTargetMessage");
			}
		}
	}

	public bool HasTargetMessage => !string.IsNullOrEmpty(_targetMessage);

	public ICommand SaveTargetCommand => _saveTarget ?? (_saveTarget = new RelayCommand(SaveTarget, () => !_main.IsBusy));

	public IEnumerable<string> OfficeProducts => _main.Services.Settings.Office.Products.Select((OfficeProduct p) => $"{p.Label}  ({p.ProductId}, canal {p.Channel})");

	public string KeyFolder => _main.Services.Paths.Root;

	public string DataFolder => _main.Services.Paths.DataRoot;

	public string OdtStatus
	{
		get
		{
			if (!File.Exists(_main.Services.Paths.Resolve(_main.Services.Settings.Office.SetupPath)))
			{
				return "Office Deployment Tool absent (" + _main.Services.Settings.Office.SetupPath + ")";
			}
			return "Office Deployment Tool présent";
		}
	}

	public string Version => _main.AppVersion;

	public SettingsViewModel(MainViewModel main)
	{
		_main = main;
		AddSoftwareCommand = new RelayCommand(() =>
		{
			Software.Add(new SoftwareRow("Nouveau logiciel", "Editeur.Logiciel", isDefault: false));
		});
		RemoveSoftwareCommand = new RelayCommand((object? p) =>
		{
			if (p is SoftwareRow item)
			{
				Software.Remove(item);
			}
		});
		SaveSoftwareCommand = new RelayCommand(SaveSoftware, () => !_main.IsBusy);
		ResetSoftwareCommand = new RelayCommand(LoadSoftware);
		OpenConfigCommand = new RelayCommand(() =>
		{
			MainViewModel.OpenInExplorer(_main.Services.Paths.ConfigDir);
		});
		RemoveTechnicianCommand = new RelayCommand(RemoveTechnician);
		LoadSoftware();
		RefreshTechnicians();
	}

	private void SaveTarget()
	{
		string targetVersion = TargetVersion;
		if (!AppSettings.IsWindowsVersion(targetVersion))
		{
			TargetMessage = "Format attendu : deux chiffres, « H », puis 1 ou 2 (ex. 26H2).";
			return;
		}
		AppSettings settings = _main.Services.Settings;
		AppSettings updated = new AppSettings
		{
			Version = settings.Version,
			Brand = settings.Brand,
			Office = settings.Office,
			Software = settings.Software,
			Windows = new WindowsSettings
			{
				TargetVersion = targetVersion
			}
		};
		try
		{
			_main.Services.SaveSettings(updated);
			TargetMessage = "Version visée enregistrée : Windows 11 " + targetVersion + ".";
			_main.Services.Logger.Write(LogLevel.Info, "Paramètres", "Version de Windows visée : " + targetVersion + ".");
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			TargetMessage = "Enregistrement impossible : " + ex.Message;
		}
	}

	private void SetTheme(ThemeChoice theme)
	{
		_main.Services.Preferences.Theme = theme;
		_main.Services.SavePreferences();
		ThemeService.Apply(theme);
		OnPropertyChanged("IsDark");
		OnPropertyChanged("IsLight");
	}

	public void RefreshTechnicians()
	{
		Technicians.Clear();
		foreach (string technician in _main.Services.Preferences.Technicians)
		{
			Technicians.Add(technician);
		}
	}

	private void RemoveTechnician(object? p)
	{
		string name = p as string;
		if (name != null && !string.Equals(name, _main.Technician, StringComparison.OrdinalIgnoreCase))
		{
			_main.Services.Preferences.Technicians.RemoveAll((string t) => string.Equals(t, name, StringComparison.OrdinalIgnoreCase));
			_main.Services.SavePreferences();
			RefreshTechnicians();
		}
	}

	private void LoadSoftware()
	{
		Software.Clear();
		foreach (SoftwareItem item in _main.Services.Settings.Software)
		{
			Software.Add(new SoftwareRow(item.Name, item.WingetId, item.Default));
		}
		SaveMessage = null;
	}

	private void SaveSoftware()
	{
		List<string> list = (from r in Software
			where string.IsNullOrWhiteSpace(r.Name) || !AppSettings.IsValidWingetId(r.WingetId?.Trim())
			select r.Name).ToList();
		if (list.Count > 0)
		{
			SaveKind = "error";
			SaveMessage = "Non enregistré : identifiant winget invalide pour " + string.Join(", ", list) + " (lettres, chiffres, points et tirets uniquement).";
			return;
		}
		AppSettings settings = _main.Services.Settings;
		AppSettings appSettings = new AppSettings
		{
			Version = settings.Version,
			Brand = settings.Brand,
			Office = settings.Office,
			Windows = settings.Windows,
			Software = Software.Select((SoftwareRow r) => new SoftwareItem
			{
				Name = r.Name.Trim(),
				WingetId = r.WingetId.Trim(),
				Default = r.Default
			}).ToList()
		};
		try
		{
			IReadOnlyList<string> readOnlyList = _main.Services.SaveSettings(appSettings);
			SaveKind = ((readOnlyList.Count == 0) ? "ok" : "warn");
			SaveMessage = ((readOnlyList.Count == 0) ? "Catalogue enregistré sur la clé." : string.Join(" ", readOnlyList));
			_main.Services.Logger.Write(LogLevel.Info, "Paramètres", $"Catalogue de logiciels modifié ({appSettings.Software.Count} logiciels).");
			_main.Preparation.RebuildSoftware();
			LoadSoftwareKeepMessage();
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			SaveKind = "error";
			SaveMessage = "Enregistrement impossible : " + ex.Message;
		}
	}

	private void LoadSoftwareKeepMessage()
	{
		string saveMessage = SaveMessage;
		LoadSoftware();
		SaveMessage = saveMessage;
	}
}
