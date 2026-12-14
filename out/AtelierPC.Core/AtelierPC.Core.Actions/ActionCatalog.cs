using System.Collections.Generic;
using System.Linq;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Diagnostics;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Model;

namespace AtelierPC.Core.Actions;

public static class ActionCatalog
{
	public static IReadOnlyList<ActionDefinition> CreateAll()
	{
		return PreparationActions.Create().Concat(UpgradeActions.Create()).Concat(MaintenanceActions.Create())
			.Concat(OptimizationActions.Create())
			.Concat(PcDiagnosticActions.Create())
			.Concat(DiagnosticActions.Create())
			.Concat(DiskActions.Create())
			.Concat(RecoveryActions.Create())
			.Concat(BenchActions.Create())
			.Concat(PrivacyActions.Create())
			.Concat(WorkshopActions.Create())
			.Concat(PersonalizationActions.Create())
			.ToList();
	}

	public static IReadOnlyList<string> Validate(IReadOnlyList<ActionDefinition> actions)
	{
		List<string> list = new List<string>();
		foreach (IGrouping<string, ActionDefinition> item in from a in actions
			group a by a.Id into g
			where g.Count() > 1
			select g)
		{
			list.Add("Identifiant en double : " + item.Key);
		}
		foreach (ActionDefinition action in actions)
		{
			if (string.IsNullOrWhiteSpace(action.Title) || string.IsNullOrWhiteSpace(action.Description))
			{
				list.Add(action.Id + " : titre ou description manquant");
			}
			if (action.Risk == RiskLevel.Sensible && action.Confirmation == null)
			{
				list.Add(action.Id + " : action sensible sans message de confirmation");
			}
			if (action.Undo == null && action.UndoConfirmation != null)
			{
				list.Add(action.Id + " : confirmation d'annulation sans action d'annulation");
			}
		}
		return list;
	}
}
