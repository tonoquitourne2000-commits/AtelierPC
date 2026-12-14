using System;
using System.Threading.Tasks;
using AtelierPC.Core.Execution;

namespace AtelierPC.Core.Model;

public sealed class ActionDefinition
{
	public required string Id { get; init; }

	public required string Title { get; init; }

	public required string Description { get; init; }

	public required AppPage Page { get; init; }

	public required RiskLevel Risk { get; init; }

	public required Func<ActionContext, Task<ActionResult>> Run { get; init; }

	public string RunLabel { get; init; } = "Exécuter";

	public string? Confirmation { get; init; }

	public bool NeedsInternet { get; init; }

	public bool Cancellable { get; init; }

	public string? EstimatedDuration { get; init; }

	public Func<ActionContext, Task<ActionResult>>? Undo { get; init; }

	public string UndoLabel { get; init; } = "Annuler";

	public string? UndoConfirmation { get; init; }

	public Func<ActionContext, Task<string?>>? ReadState { get; init; }

	public ActionInputKind Input { get; init; }

	public string? Note { get; init; }

	public bool HiddenFromCards { get; init; }

	public bool NeedsConfirmation
	{
		get
		{
			if (Risk != RiskLevel.Sensible)
			{
				return Confirmation != null;
			}
			return true;
		}
	}
}
