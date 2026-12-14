using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using AtelierPC.Core.Config;
using AtelierPC.Core.Logging;
using AtelierPC.Dialogs;
using AtelierPC.Services;
using AtelierPC.ViewModels;

namespace AtelierPC;

public partial class App : Application
{
	private Mutex? _singleInstance;

	private AppServices? _services;

	private bool _showingError;

	private DateTime _lastErrorDialog = DateTime.MinValue;

	protected override async void OnStartup(StartupEventArgs e)
	{
		base.OnStartup(e);
		DispatcherUnhandledException += OnDispatcherUnhandledException;
		AppDomain.CurrentDomain.UnhandledException += (object _, UnhandledExceptionEventArgs args) =>
		{
			LogCrash(args.ExceptionObject as Exception);
		};
		TaskScheduler.UnobservedTaskException += (object? _, UnobservedTaskExceptionEventArgs args) =>
		{
			LogCrash(args.Exception);
			args.SetObserved();
		};
		_singleInstance = new Mutex(initiallyOwned: true, "Local\\AtelierPC_FHInformatique54", out var createdNew);
		if (!createdNew)
		{
			DialogService.Inform("AtelierPC est déjà ouvert", "Une autre fenêtre d'AtelierPC est déjà ouverte sur ce poste.");
			Shutdown();
			return;
		}
		try
		{
			KitPaths kitPaths = new KitPaths(AppContext.BaseDirectory);
			Preferences value = JsonStore.Load(kitPaths.PreferencesFile, () => new Preferences()).Value;
			value.Normalize();
			ThemeService.Apply(value.Theme);
			string text = value.LastTechnician;
			if (text == null)
			{
				TechnicianDialog technicianDialog = new TechnicianDialog(value.Technicians, null, allowCancel: false);
				if (technicianDialog.ShowDialog() != true || technicianDialog.SelectedName == null)
				{
					Shutdown();
					return;
				}
				text = technicianDialog.SelectedName;
				if (!value.Technicians.Contains(text, StringComparer.OrdinalIgnoreCase))
				{
					value.Technicians.Add(text);
				}
				value.LastTechnician = text;
			}
			_services = new AppServices(text, value, kitPaths);
			_services.SavePreferences();
			MainViewModel mainViewModel = new MainViewModel(_services);
			MainWindow mainWindow = (MainWindow)(MainWindow = new MainWindow(mainViewModel));
			ShutdownMode = ShutdownMode.OnMainWindowClose;
			mainWindow.Show();
			await mainViewModel.StartAsync();
		}
		catch (Exception ex)
		{
			LogCrash(ex);
			DialogService.Inform("AtelierPC ne peut pas démarrer", ex.Message, DialogKind.Error);
			Shutdown(1);
		}
	}

	protected override void OnExit(ExitEventArgs e)
	{
		_services?.Dispose();
		try
		{
			_singleInstance?.ReleaseMutex();
		}
		catch (ApplicationException)
		{
		}
		_singleInstance?.Dispose();
		base.OnExit(e);
	}

	private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
	{
		e.Handled = true;
		LogCrash(e.Exception);
		if (_showingError || DateTime.Now - _lastErrorDialog < TimeSpan.FromSeconds(10L))
		{
			return;
		}
		_showingError = true;
		try
		{
			DialogService.Inform("Erreur inattendue", e.Exception.Message + "\n\nL'erreur est enregistrée dans le journal. AtelierPC reste ouvert.", DialogKind.Error);
		}
		finally
		{
			_showingError = false;
			_lastErrorDialog = DateTime.Now;
		}
	}

	private void LogCrash(Exception? ex)
	{
		if (ex == null)
		{
			return;
		}
		try
		{
			if (_services != null)
			{
				_services.Logger.Write(LogLevel.Error, "AtelierPC", "Erreur inattendue : " + ex.GetType().Name + " : " + ex.Message);
				return;
			}
			File.AppendAllText(Path.Combine(KitPaths.IsWritable(AppContext.BaseDirectory) ? AppContext.BaseDirectory : Path.GetTempPath(), "AtelierPC_erreur_demarrage.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {Redactor.Apply(ex.ToString())}{Environment.NewLine}");
		}
		catch
		{
		}
	}
}
