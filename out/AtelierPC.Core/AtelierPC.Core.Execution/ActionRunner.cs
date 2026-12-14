using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AtelierPC.Core.Config;
using AtelierPC.Core.Info;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;

namespace AtelierPC.Core.Execution;

public sealed class ActionRunner
{
	private readonly IProcessRunner _processes;

	private readonly IScriptHost _scripts;

	private readonly AppLogger _logger;

	private readonly KitPaths _paths;

	private readonly Func<AppSettings> _settings;

	private readonly Func<bool> _simulation;

	private readonly ISystemTools _tools;

	private int _busy;

	public string MachineName { get; }

	public bool IsBusy => Volatile.Read(in _busy) == 1;

	public ActionRunner(IProcessRunner processes, IScriptHost scripts, AppLogger logger, KitPaths paths, Func<AppSettings> settings, Func<bool> simulation, string machineName, ISystemTools? tools = null)
	{
		_processes = processes;
		_scripts = scripts;
		_logger = logger;
		_paths = paths;
		_settings = settings;
		_simulation = simulation;
		_tools = tools ?? new SystemTools();
		MachineName = machineName;
	}

	public async Task<ActionResult> RunAsync(ActionDefinition action, bool undo, ActionInputs? inputs, IProgress<ProgressInfo>? progress, CancellationToken token)
	{
		Func<ActionContext, Task<ActionResult>> body = (undo ? action.Undo : action.Run);
		if (body == null)
		{
			return ActionResult.Failed("Cette action ne peut pas être annulée.");
		}
		if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
		{
			return ActionResult.Failed("Une autre action est déjà en cours.");
		}
		string name = (undo ? (action.Title + " (" + action.UndoLabel + ")") : action.Title);
		bool flag = _simulation();
		try
		{
			_logger.Write(LogLevel.Start, name, flag ? "Début (MODE SIMULATION : aucune modification)" : "Début");
			ActionContext ctx = new ActionContext
			{
				Runner = _processes,
				Scripts = _scripts,
				Logger = _logger,
				Paths = _paths,
				Settings = _settings(),
				ActionName = name,
				MachineName = MachineName,
				Progress = progress,
				Token = token,
				Simulation = flag,
				Inputs = (inputs ?? new ActionInputs()),
				Tools = _tools
			};
			ActionResult actionResult;
			try
			{
				actionResult = await Task.Run(() => body(ctx), CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (OperationCanceledException)
			{
				actionResult = ActionResult.Cancelled();
			}
			catch (Exception ex2)
			{
				actionResult = ActionResult.Failed("Erreur inattendue : " + ex2.Message);
				_logger.Write(LogLevel.Error, name, ex2.GetType().Name + " : " + ex2.Message);
			}
			if (ctx.SimulatedCount > 0 && actionResult.Status != ActionStatus.Annule)
			{
				actionResult = actionResult with
				{
					Message = "[Simulation] " + actionResult.Message
				};
			}
			_logger.Write(LogLevel.End, name, LogEntry.EndMessage(actionResult));
			return actionResult;
		}
		finally
		{
			Volatile.Write(ref _busy, 0);
		}
	}

	public ActionContext ToolContext(string name, CancellationToken token)
	{
		return new ActionContext
		{
			Runner = _processes,
			Scripts = _scripts,
			Logger = _logger,
			Paths = _paths,
			Settings = _settings(),
			ActionName = name,
			MachineName = MachineName,
			Token = token,
			Simulation = _simulation(),
			Tools = _tools
		};
	}

	public ActionContext CreateReadContext(string name, CancellationToken token = default(CancellationToken))
	{
		return new ActionContext
		{
			Runner = _processes,
			Scripts = _scripts,
			Logger = new AppLogger
			{
				Technician = _logger.Technician
			},
			Paths = _paths,
			Settings = _settings(),
			ActionName = name,
			MachineName = MachineName,
			Token = token,
			Simulation = true,
			Tools = _tools
		};
	}

	public async Task<SystemSnapshot?> ReadSystemAsync(CancellationToken token = default(CancellationToken))
	{
		ScriptRunResult scriptRunResult = await CreateReadContext("Fiche du poste", token).RunScript("SystemInfo.ps1", null, readOnly: true, null, TimeSpan.FromMinutes(2L), quiet: true).ConfigureAwait(continueOnCapturedContext: false);
		object result;
		if (scriptRunResult.Json.Count <= 0)
		{
			result = null;
		}
		else
		{
			IReadOnlyList<string> json = scriptRunResult.Json;
			result = SystemSnapshot.FromJson(json[json.Count - 1]);
		}
		return (SystemSnapshot?)result;
	}
}
