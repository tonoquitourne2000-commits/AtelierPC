using System.IO;
using System.Reflection;
using AtelierPC.Core.Actions;
using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Core.State;

namespace AtelierPC.Services;

/// <summary>Services partagés de l'application, créés une fois au démarrage.</summary>
public sealed class AppServices : IDisposable
{
    public KitPaths Paths { get; }
    public AppSettings Settings { get; private set; }
    public Preferences Preferences { get; }
    public AppLogger Logger { get; }
    public ScriptHost Scripts { get; }
    public ActionRunner Runner { get; }
    public StateStore States { get; }
    public IReadOnlyList<ActionDefinition> Actions { get; }
    public string MachineName { get; } = Environment.MachineName;
    public string LogFile { get; }
    public IReadOnlyList<string> StartupWarnings { get; }
    public string Version { get; } =
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

    public AppServices(string technician, Preferences preferences, KitPaths paths)
    {
        Paths = paths;
        Preferences = preferences;
        var warnings = new List<string>();

        var loaded = JsonStore.Load(paths.SettingsFile, AppSettings.CreateDefault);
        Settings = loaded.Value;
        if (loaded.Error is not null) warnings.Add(loaded.Error);
        warnings.AddRange(Settings.Normalize());
        if (loaded.Created && KitPaths.IsWritable(paths.ConfigDir))
        {
            try { JsonStore.Save(paths.SettingsFile, Settings); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        if (!paths.DataOnKey)
            warnings.Add($"La clé est protégée en écriture : journaux et rapports sont enregistrés dans {paths.DataRoot}.");

        Logger = new AppLogger { Technician = technician };
        var sink = new FileLogSink(paths.LogsDir, MachineName, DateTime.Now);
        LogFile = sink.FilePath;
        Logger.AddSink(sink);

        Scripts = new ScriptHost();
        States = new StateStore(paths);
        Actions = ActionCatalog.CreateAll();
        Runner = new ActionRunner(new ProcessRunner(), Scripts, Logger, paths, () => Settings, () => Preferences.Simulation, MachineName);
        StartupWarnings = warnings;
    }

    public ActionDefinition Action(string id) => Actions.First(a => a.Id == id);

    public void SavePreferences()
    {
        try { JsonStore.Save(Paths.PreferencesFile, Preferences); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* clé protégée : préférences non conservées */ }
    }

    /// <summary>Enregistre un nouveau catalogue après validation. Renvoie les problèmes éventuels.</summary>
    public IReadOnlyList<string> SaveSettings(AppSettings updated)
    {
        var problems = updated.Normalize();
        JsonStore.Save(Paths.SettingsFile, updated);
        Settings = updated;
        return problems;
    }

    public void Dispose() => Scripts.Dispose();
}
