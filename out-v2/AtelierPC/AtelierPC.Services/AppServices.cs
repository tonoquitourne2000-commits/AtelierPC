using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AtelierPC.Core.Actions;
using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Core.State;

namespace AtelierPC.Services;

public sealed class AppServices : IDisposable
{
	public KitPaths Paths { get; }

	public AppSettings Settings { get; private set; }

	public Preferences Preferences { get; }

	public AppLogger Logger { get; }

	public ScriptHost Scripts { get; }

	public ActionRunner Runner { get; }

	public StateStore States { get; }

	public SensorService Sensors { get; }

	public IReadOnlyList<ActionDefinition> Actions { get; }

	public string MachineName { get; } = Environment.MachineName;

	public string LogFile { get; }

	public IReadOnlyList<string> StartupWarnings { get; }

	public string Version { get; } = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

	public AppServices(string technician, Preferences preferences, KitPaths paths)
	{
		Paths = paths;
		Preferences = preferences;
		List<string> list = new List<string>();
		JsonStore.LoadResult<AppSettings> loadResult = JsonStore.Load(paths.SettingsFile, AppSettings.CreateDefault);
		Settings = loadResult.Value;
		if (loadResult.Error != null)
		{
			list.Add(loadResult.Error);
		}
		bool flag = loadResult.Error == null && !loadResult.Created && Settings.Migrate();
		list.AddRange(Settings.Normalize());
		if ((loadResult.Created | flag) && KitPaths.IsWritable(paths.ConfigDir))
		{
			try
			{
				JsonStore.Save(paths.SettingsFile, Settings);
			}
			catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
			{
			}
		}
		if (!paths.DataOnKey)
		{
			list.Add("La clé est protégée en écriture : journaux et rapports sont enregistrés dans " + paths.DataRoot + ".");
		}
		Logger = new AppLogger
		{
			Technician = technician
		};
		FileLogSink fileLogSink = new FileLogSink(paths.LogsDir, MachineName, DateTime.Now);
		LogFile = fileLogSink.FilePath;
		Logger.AddSink(fileLogSink);
		Scripts = new ScriptHost();
		States = new StateStore(paths);
		Sensors = new SensorService();
		Actions = ActionCatalog.CreateAll().Concat(GpuBenchmark.Create(() => Sensors)).ToList();
		Runner = new ActionRunner(new ProcessRunner(), Scripts, Logger, paths, () => Settings, () => Preferences.Simulation, MachineName);
		StartupWarnings = list;
	}

	public ActionDefinition Action(string id)
	{
		return Actions.First((ActionDefinition a) => a.Id == id);
	}

	public void SavePreferences()
	{
		try
		{
			JsonStore.Save(Paths.PreferencesFile, Preferences);
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
		}
	}

	public IReadOnlyList<string> SaveSettings(AppSettings updated)
	{
		List<string> result = updated.Normalize();
		JsonStore.Save(Paths.SettingsFile, updated);
		Settings = updated;
		return result;
	}

	public void Dispose()
	{
		Sensors.Dispose();
		Scripts.Dispose();
	}
}
