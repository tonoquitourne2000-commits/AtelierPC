using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using AtelierPC.Core.Actions;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Info;
using AtelierPC.Core.State;
using Microsoft.Win32;

namespace AtelierPC.ViewModels;

public sealed class RecoveryViewModel : ObservableObject
{
	private readonly MainViewModel _main;

	private bool _isLoading;

	private string? _snapshotInfo;

	private string? _sourceFolder;

	private string? _destinationFolder;

	public ActionCardViewModel SmartCard { get; }

	public ActionCardViewModel RescueCard { get; }

	public ICommand QuickScanCommand { get; }

	public ICommand FullScanCommand { get; }

	public ICommand BrowseSourceCommand { get; }

	public ICommand BrowseDestinationCommand { get; }

	public ICommand RescueCommand { get; }

	public string QuickScanDescription { get; }

	public ObservableCollection<SmartDiskRow> SmartDisks { get; } = new ObservableCollection<SmartDiskRow>();

	public bool HasSmartDisks => SmartDisks.Count > 0;

	public string? SourceFolder
	{
		get
		{
			return _sourceFolder;
		}
		set
		{
			if (Set(ref _sourceFolder, value, "SourceFolder"))
			{
				CommandManager.InvalidateRequerySuggested();
			}
		}
	}

	public string? DestinationFolder
	{
		get
		{
			return _destinationFolder;
		}
		set
		{
			if (Set(ref _destinationFolder, value, "DestinationFolder"))
			{
				CommandManager.InvalidateRequerySuggested();
			}
		}
	}

	public ActionCardViewModel LabOnCard { get; }

	public ActionCardViewModel LabOffCard { get; }

	public ObservableCollection<StateRow> Rows { get; } = new ObservableCollection<StateRow>();

	public ObservableCollection<DiskRow> Disks { get; } = new ObservableCollection<DiskRow>();

	public ICommand ReadOnlyOnlineCommand { get; }

	public ICommand OfflineCommand { get; }

	public ICommand AllowWriteCommand { get; }

	public ICommand RefreshCommand { get; }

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

	public bool LabActive => _main.LabActive;

	public string? SnapshotInfo
	{
		get
		{
			return _snapshotInfo;
		}
		private set
		{
			Set(ref _snapshotInfo, value, "SnapshotInfo");
		}
	}

	public bool HasDisks => Disks.Count > 0;

	public RecoveryViewModel(MainViewModel main)
	{
		_main = main;
		LabOnCard = main.Card("mode-labo-activer");
		LabOffCard = main.Card("mode-labo-desactiver");
		ActionCardViewModel readOnly = main.Card("disque-lecture-seule");
		ActionCardViewModel offline = main.Card("disque-hors-ligne");
		ActionCardViewModel write = main.Card("disque-ecriture-autorisee");
		ReadOnlyOnlineCommand = new AsyncCommand((object? p) => _main.RunActionAsync(readOnly, undo: false, p), (object? p) => !_main.IsBusy && p is int);
		OfflineCommand = new AsyncCommand((object? p) => _main.RunActionAsync(offline, undo: false, p), (object? p) => !_main.IsBusy && p is int);
		AllowWriteCommand = new AsyncCommand((object? p) => _main.RunActionAsync(write, undo: false, p), (object? p) => !_main.IsBusy && p is int);
		RefreshCommand = new AsyncCommand(RefreshAsync, () => !IsLoading);
		SmartCard = main.Card("smart-analyser");
		ActionCardViewModel quick = main.Card("surface-rapide");
		ActionCardViewModel full = main.Card("surface-complete");
		RescueCard = main.Card("sauvetage-donnees");
		QuickScanCommand = new AsyncCommand((object? p) => _main.RunActionAsync(quick, undo: false, p), (object? p) => !_main.IsBusy && p is int);
		FullScanCommand = new AsyncCommand((object? p) => _main.RunActionAsync(full, undo: false, p), (object? p) => !_main.IsBusy && p is int);
		BrowseSourceCommand = new RelayCommand(() =>
		{
			SourceFolder = PickFolder("Dossier ou lecteur à sauver", SourceFolder) ?? SourceFolder;
		});
		BrowseDestinationCommand = new RelayCommand(() =>
		{
			DestinationFolder = PickFolder("Destination de la copie (autre disque)", DestinationFolder) ?? DestinationFolder;
		});
		RescueCommand = new AsyncCommand(() => _main.RunActionAsync(RescueCard, undo: false, new ActionInputs
		{
			SourceFolder = SourceFolder,
			DestinationFolder = DestinationFolder
		}), () => !_main.IsBusy && !string.IsNullOrWhiteSpace(SourceFolder) && !string.IsNullOrWhiteSpace(DestinationFolder));
		QuickScanDescription = quick.Description;
	}

	private static string? PickFolder(string title, string? current)
	{
		OpenFolderDialog openFolderDialog = new OpenFolderDialog
		{
			Title = title,
			Multiselect = false
		};
		if (!string.IsNullOrWhiteSpace(current) && Directory.Exists(current))
		{
			openFolderDialog.InitialDirectory = current;
		}
		if (openFolderDialog.ShowDialog() != true)
		{
			return null;
		}
		return openFolderDialog.FolderName;
	}

	public void SetSmart(IReadOnlyList<DiskHealthEntry> entries)
	{
		SmartDisks.Clear();
		foreach (DiskHealthEntry entry in entries)
		{
			SmartDisks.Add(new SmartDiskRow(entry));
		}
		OnPropertyChanged("HasSmartDisks");
	}

	public async Task RefreshAsync()
	{
		if (IsLoading)
		{
			return;
		}
		IsLoading = true;
		try
		{
			_main.RefreshLabState();
			OnPropertyChanged("LabActive");
			ActionContext ctx = _main.Services.Runner.CreateReadContext("Récupération");
			LabSnapshot labSnapshot = await Task.Run(() => RecoveryActions.ReadCurrentState(ctx));
			LabSnapshot labSnapshot2 = _main.Services.States.LoadLab(_main.MachineName);
			SnapshotInfo = ((labSnapshot2 == null) ? "Aucun état d'origine sauvegardé : le mode labo n'est pas actif sur ce poste." : $"État d'origine sauvegardé le {labSnapshot2.CreatedAt:dd/MM/yyyy à HH:mm} par {labSnapshot2.Technician}.");
			Rows.Clear();
			Row("Montage automatique", (labSnapshot2 == null) ? null : OnOff(WindowsOps.AutomountEnabled(labSnapshot2)), OnOff(WindowsOps.AutomountEnabled(labSnapshot)));
			Row("Politique SAN (nouveaux disques)", (labSnapshot2 == null) ? null : SanPolicyNames.Describe(labSnapshot2.SanPolicy), SanPolicyNames.Describe(labSnapshot.SanPolicy));
			Row("TRIM NTFS", (labSnapshot2 == null) ? null : Trim(labSnapshot2.TrimNtfsDisabled), Trim(labSnapshot.TrimNtfsDisabled));
			if (labSnapshot.TrimRefsDisabled.HasValue || (labSnapshot2?.TrimRefsDisabled).HasValue)
			{
				Row("TRIM ReFS", (labSnapshot2 == null) ? null : Trim(labSnapshot2.TrimRefsDisabled), Trim(labSnapshot.TrimRefsDisabled));
			}
			Row("Veille sur secteur", (labSnapshot2 == null) ? null : WindowsOps.DescribeSeconds(labSnapshot2.StandbyAcSeconds), WindowsOps.DescribeSeconds(labSnapshot.StandbyAcSeconds));
			Row("Arrêt des disques sur secteur", (labSnapshot2 == null) ? null : WindowsOps.DescribeSeconds(labSnapshot2.DiskAcSeconds), WindowsOps.DescribeSeconds(labSnapshot.DiskAcSeconds));
			List<DiskInfo> list = await Task.Run(() => RecoveryActions.ReadDisks(ctx));
			DiskHealthSummary diskHealthSummary = DiskActions.LoadSummary(_main.Services.Paths, _main.MachineName);
			Disks.Clear();
			foreach (DiskInfo d in list)
			{
				DiskHealthLine diskHealthLine = diskHealthSummary?.Disks.FirstOrDefault((DiskHealthLine x) => x.Number == d.Number);
				ObservableCollection<DiskRow> disks = Disks;
				DiskRow diskRow = new DiskRow(d)
				{
					SmartHealth = ((diskHealthLine == null) ? null : ("SMART : " + SmartEvaluator.Label(diskHealthLine.Health)))
				};
				DiskRow diskRow2 = diskRow;
				diskRow2.SmartKind = diskHealthLine?.Health switch
				{
					DiskHealth.Bon => "ok", 
					DiskHealth.Prudence => "warn", 
					DiskHealth.Mauvais => "error", 
					_ => "info", 
				};
				disks.Add(diskRow);
			}
			OnPropertyChanged("HasDisks");
		}
		catch (Exception ex)
		{
			SnapshotInfo = "Lecture de l'état impossible : " + ex.Message;
		}
		finally
		{
			IsLoading = false;
		}
		void Row(string label, string? b, string n)
		{
			Rows.Add(new StateRow(label, b ?? "—", n, b != null && b != n));
		}
	}

	private static string OnOff(bool on)
	{
		if (!on)
		{
			return "Désactivé";
		}
		return "Activé";
	}

	private static string Trim(bool? disabled)
	{
		if (disabled.HasValue)
		{
			if (disabled == true)
			{
				return "Désactivé";
			}
			return "Activé";
		}
		return "Inconnu";
	}
}
