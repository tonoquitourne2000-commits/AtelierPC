using System.Collections.Generic;
using AtelierPC.Core.Model;
using AtelierPC.Core.Parsing;

namespace AtelierPC.Core.Execution;

public sealed record ScriptRunResult(ProcessOutcome Outcome, ScriptMessage.Result? Result, IReadOnlyList<string> Json, IReadOnlyList<string> Warnings, IReadOnlyList<string> Errors)
{
	public ActionResult ToActionResult(string what)
	{
		if (Outcome.Simulated)
		{
			return ActionResult.Ok(what + " : simulé.");
		}
		if (Outcome.TimedOut)
		{
			return ActionResult.Failed(what + " : délai dépassé.");
		}
		ScriptMessage.Result result = Result;
		if ((object)result != null)
		{
			string status = result.Status;
			if (!(status == "OK"))
			{
				if (status == "WARN")
				{
					return ActionResult.Warning(result.Text, result.Reboot);
				}
				return ActionResult.Failed(result.Text);
			}
			return ActionResult.Ok(result.Text, result.Reboot);
		}
		if (Errors.Count > 0)
		{
			IReadOnlyList<string> errors = Errors;
			return ActionResult.Failed(what + " : " + errors[errors.Count - 1]);
		}
		if (Outcome.ExitCode != 0)
		{
			return ActionResult.Failed($"{what} : le script s'est terminé avec le code {Outcome.ExitCode}.");
		}
		return ActionResult.Ok(what + " : terminé.");
	}
}
