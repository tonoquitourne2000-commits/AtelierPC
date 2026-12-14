using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AtelierPC.Core.Config;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Core.Parsing;

namespace AtelierPC.Core.Execution;

public sealed class ActionContext
{
	private string _currentStep = string.Empty;

	private int _simulated;

	public required IProcessRunner Runner { get; init; }

	public required IScriptHost Scripts { get; init; }

	public required AppLogger Logger { get; init; }

	public required KitPaths Paths { get; init; }

	public required AppSettings Settings { get; init; }

	public required string ActionName { get; init; }

	public required string MachineName { get; init; }

	public IProgress<ProgressInfo>? Progress { get; init; }

	public CancellationToken Token { get; init; }

	public bool Simulation { get; init; }

	public ActionInputs Inputs { get; init; } = new ActionInputs();

	public ISystemTools Tools { get; init; } = new SystemTools();

	public Func<DateTime> Now { get; init; } = () => DateTime.Now;

	public int SimulatedCount => Volatile.Read(in _simulated);

	public string Technician => Logger.Technician;

	public void MarkSimulated()
	{
		Interlocked.Increment(ref _simulated);
	}

	public void Info(string message)
	{
		Logger.Write(LogLevel.Info, ActionName, message);
	}

	public void Ok(string message)
	{
		Logger.Write(LogLevel.Ok, ActionName, message);
	}

	public void Warn(string message)
	{
		Logger.Write(LogLevel.Warn, ActionName, message);
	}

	public void Error(string message)
	{
		Logger.Write(LogLevel.Error, ActionName, message);
	}

	public void Step(string text, double? percent = null)
	{
		_currentStep = text;
		Logger.Write(LogLevel.Info, ActionName, text);
		Progress?.Report(new ProgressInfo(text, percent));
	}

	public void ReportPercent(double percent)
	{
		Progress?.Report(new ProgressInfo(_currentStep, percent));
	}

	public async Task<ProcessOutcome> Exec(ProcessSpec spec, bool trackPercent = false)
	{
		Token.ThrowIfCancellationRequested();
		if (Simulation && !spec.ReadOnly)
		{
			MarkSimulated();
			Logger.Write(LogLevel.Command, ActionName, "[SIMULATION] " + spec.DisplayCommand);
			return new ProcessOutcome(0, Array.Empty<string>(), TimedOut: false, Simulated: true);
		}
		Logger.Write(LogLevel.Command, ActionName, spec.DisplayCommand);
		ProcessOutcome processOutcome = await Runner.RunAsync(spec, (string line) =>
		{
			if (trackPercent)
			{
				double? num = PercentParser.TryParse(line);
				if (num.HasValue)
				{
					double valueOrDefault = num.GetValueOrDefault();
					ReportPercent(valueOrDefault);
					return;
				}
			}
			if (!PercentParser.IsBareProgress(line) && !spec.QuietOutput)
			{
				Logger.Write(LogLevel.Output, ActionName, line);
			}
		}, Token).ConfigureAwait(continueOnCapturedContext: false);
		if (processOutcome.TimedOut)
		{
			Warn(Path.GetFileName(spec.FileName) + " : délai dépassé, commande arrêtée.");
		}
		return processOutcome;
	}

	public Task<ProcessOutcome> Exec(string file, params string[] args)
	{
		return Exec(new ProcessSpec(file, args));
	}

	public Task<ProcessOutcome> OpenInShell(string target)
	{
		return Exec(new ProcessSpec(Path.Combine(Tools.WindowsDir, "explorer.exe"), new string[1] { target })
		{
			ReadOnly = true,
			Detached = true
		});
	}

	public Task<ProcessOutcome> Read(string file, params string[] args)
	{
		return Exec(new ProcessSpec(file, args)
		{
			ReadOnly = true,
			QuietOutput = true
		});
	}

	public async Task<ScriptRunResult> RunScript(string scriptName, IReadOnlyList<string>? args = null, bool readOnly = false, string? secretStdin = null, TimeSpan? timeout = null, bool quiet = false)
	{
		List<string> list = new List<string>
		{
			"-NoLogo",
			"-NoProfile",
			"-NonInteractive",
			"-ExecutionPolicy",
			"Bypass",
			"-File",
			Scripts.GetScriptPath(scriptName)
		};
		if (args != null)
		{
			list.AddRange(args);
		}
		ProcessSpec spec = new ProcessSpec(Scripts.PowerShellPath, list)
		{
			Encoding = OutputEncoding.Utf8,
			ReadOnly = readOnly,
			SecretStdin = secretStdin,
			Timeout = timeout,
			QuietOutput = true
		};
		Token.ThrowIfCancellationRequested();
		if (Simulation && !readOnly)
		{
			MarkSimulated();
			Logger.Write(LogLevel.Command, ActionName, "[SIMULATION] script " + scriptName);
			return new ScriptRunResult(new ProcessOutcome(0, Array.Empty<string>(), TimedOut: false, Simulated: true), null, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>());
		}
		Logger.Write(LogLevel.Command, ActionName, "script " + scriptName + ((args != null && args.Count > 0) ? (" " + string.Join(' ', args)) : string.Empty));
		ScriptMessage.Result result = null;
		List<string> json = new List<string>();
		List<string> warnings = new List<string>();
		List<string> errors = new List<string>();
		return new ScriptRunResult(await Runner.RunAsync(spec, (string line) =>
		{
			ScriptMessage scriptMessage = ScriptMessage.Parse(line);
			if (!(scriptMessage is ScriptMessage.Step step))
			{
				if (!(scriptMessage is ScriptMessage.Progress progress))
				{
					if (!(scriptMessage is ScriptMessage.Warning warning))
					{
						if (!(scriptMessage is ScriptMessage.Error error))
						{
							if (!(scriptMessage is ScriptMessage.Result result2))
							{
								if (!(scriptMessage is ScriptMessage.Json json2))
								{
									if (scriptMessage is ScriptMessage.Plain plain && !quiet)
									{
										Logger.Write(LogLevel.Output, ActionName, plain.Text);
									}
								}
								else
								{
									json.Add(json2.Payload);
								}
							}
							else
							{
								result = result2;
							}
						}
						else
						{
							errors.Add(error.Text);
							Error(error.Text);
						}
					}
					else
					{
						warnings.Add(warning.Text);
						Warn(warning.Text);
					}
				}
				else
				{
					if (progress.Text != null)
					{
						_currentStep = progress.Text;
					}
					ReportPercent(progress.Percent);
				}
			}
			else
			{
				Step(step.Text);
			}
		}, Token).ConfigureAwait(continueOnCapturedContext: false), result, json, warnings, errors);
	}
}
