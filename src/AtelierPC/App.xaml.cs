using System.IO;
using System.Threading;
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

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Contrôle automatique (compilation) : génère des rapports d'essai HTML et PDF puis quitte, sans interface.
        if (e.Args.Length == 2 && e.Args[0] == "--controle-rapports")
        {
            Shutdown(ReportSelfTest.Run(e.Args[1]));
            return;
        }
        if (e.Args.Length == 2 && e.Args[0] == "--controle-theme")
        {
            Shutdown(ThemeSelfTest.Run(e.Args[1]));
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => LogCrash(args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) => { LogCrash(args.Exception); args.SetObserved(); };

        // Une seule instance : deux AtelierPC lancés en même temps se gêneraient (diskpart, journaux…).
        _singleInstance = new Mutex(true, @"Local\AtelierPC_FHInformatique54", out bool first);
        if (!first)
        {
            DialogService.Inform("AtelierPC est déjà ouvert", "Une autre fenêtre d'AtelierPC est déjà ouverte sur ce poste.");
            Shutdown();
            return;
        }

        try
        {
            var paths = new KitPaths(AppContext.BaseDirectory);
            var prefsLoad = JsonStore.Load(paths.PreferencesFile, () => new Preferences());
            var prefs = prefsLoad.Value;
            prefs.Normalize();
            ThemeService.Apply(prefs.Theme);

            // Technicien : demandé au premier lancement, sinon le dernier utilisé.
            string? technician = prefs.LastTechnician;
            if (technician is null)
            {
                var dlg = new TechnicianDialog(prefs.Technicians, null, allowCancel: false);
                if (dlg.ShowDialog() != true || dlg.SelectedName is null)
                {
                    Shutdown();
                    return;
                }
                technician = dlg.SelectedName;
                if (!prefs.Technicians.Contains(technician, StringComparer.OrdinalIgnoreCase)) prefs.Technicians.Add(technician);
                prefs.LastTechnician = technician;
            }

            _services = new AppServices(technician, prefs, paths);
            _services.SavePreferences();

            var vm = new MainViewModel(_services);
            var window = new MainWindow(vm);
            MainWindow = window;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.Show();
            await vm.StartAsync();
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
        try { _singleInstance?.ReleaseMutex(); } catch (ApplicationException) { }
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private bool _showingError;
    private DateTime _lastErrorDialog = DateTime.MinValue;

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        LogCrash(e.Exception);
        // Une seule fenêtre d'erreur à la fois, et pas plus d'une toutes les 10 secondes :
        // une erreur répétée ne doit pas ouvrir une cascade de fenêtres (les suivantes restent journalisées).
        if (_showingError || DateTime.Now - _lastErrorDialog < TimeSpan.FromSeconds(10)) return;
        _showingError = true;
        try
        {
            DialogService.Inform("Erreur inattendue",
                $"{e.Exception.Message}\n\nL'erreur est enregistrée dans le journal. AtelierPC reste ouvert.", DialogKind.Error);
        }
        finally
        {
            _showingError = false;
            _lastErrorDialog = DateTime.Now;
        }
    }

    private void LogCrash(Exception? ex)
    {
        if (ex is null) return;
        try
        {
            if (_services is not null)
            {
                _services.Logger.Write(LogLevel.Error, "AtelierPC", $"Erreur inattendue : {ex.GetType().Name} : {ex.Message}");
                return;
            }
            // Avant l'initialisation complète : fichier de secours à côté de l'exécutable ou dans %TEMP%.
            var dir = KitPaths.IsWritable(AppContext.BaseDirectory) ? AppContext.BaseDirectory : Path.GetTempPath();
            File.AppendAllText(Path.Combine(dir, "AtelierPC_erreur_demarrage.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {Redactor.Apply(ex.ToString())}{Environment.NewLine}");
        }
        catch { /* rien de plus à faire */ }
    }
}
