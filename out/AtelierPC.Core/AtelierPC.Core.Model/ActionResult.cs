using System.Collections.Generic;
using System.Linq;

namespace AtelierPC.Core.Model;

public sealed record ActionResult(ActionStatus Status, string Message, bool RebootRequired = false)
{
	public object? Data { get; init; }

	public string? OutputPath { get; init; }

	public static ActionResult Ok(string message, bool reboot = false)
	{
		return new ActionResult(ActionStatus.Reussi, message, reboot);
	}

	public static ActionResult Warning(string message, bool reboot = false)
	{
		return new ActionResult(ActionStatus.ReussiAvecAvertissements, message, reboot);
	}

	public static ActionResult Failed(string message)
	{
		return new ActionResult(ActionStatus.Echec, message);
	}

	public static ActionResult Cancelled()
	{
		return new ActionResult(ActionStatus.Annule, "Opération annulée.");
	}

	public static ActionResult Combine(IEnumerable<ActionResult> results, string okMessage)
	{
		List<ActionResult> list = results.ToList();
		if (list.Count == 0)
		{
			return Ok(okMessage);
		}
		bool flag = list.Any((ActionResult r) => r.RebootRequired);
		if (list.Any((ActionResult r) => r.Status == ActionStatus.Annule))
		{
			return Cancelled() with
			{
				RebootRequired = flag
			};
		}
		List<ActionResult> list2 = list.Where((ActionResult r) => r.Status == ActionStatus.Echec).ToList();
		if (list2.Count > 0)
		{
			return new ActionResult(ActionStatus.Echec, string.Join(" ", list2.Select((ActionResult f) => f.Message)), flag);
		}
		List<ActionResult> list3 = list.Where((ActionResult r) => r.Status == ActionStatus.ReussiAvecAvertissements).ToList();
		if (list3.Count > 0)
		{
			return new ActionResult(ActionStatus.ReussiAvecAvertissements, string.Join(" ", list3.Select((ActionResult w) => w.Message)), flag);
		}
		return Ok(okMessage, flag);
	}
}
