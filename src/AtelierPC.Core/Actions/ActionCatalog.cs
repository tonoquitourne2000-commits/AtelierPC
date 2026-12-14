using AtelierPC.Core.Model;

namespace AtelierPC.Core.Actions;

/// <summary>Catalogue complet des actions d'AtelierPC.</summary>
public static class ActionCatalog
{
    public static IReadOnlyList<ActionDefinition> CreateAll() =>
        PreparationActions.Create()
            .Concat(UpgradeActions.Create())
            .Concat(MaintenanceActions.Create())
            .Concat(OptimizationActions.Create())
            .Concat(Diagnostics.PcDiagnosticActions.Create())
            .Concat(DiagnosticActions.Create())
            .Concat(Disks.DiskActions.Create())
            .Concat(RecoveryActions.Create())
            .Concat(Bench.BenchActions.Create())
            .Concat(ComfortTweaks.Create())
            .Concat(PersonalizationActions.Create())
            .Concat(PrivacyActions.Create())
            .Concat(WorkshopActions.Create())
            .ToList();

    /// <summary>Vérifie la cohérence du catalogue (identifiants uniques, confirmations des actions sensibles…).</summary>
    public static IReadOnlyList<string> Validate(IReadOnlyList<ActionDefinition> actions)
    {
        var problems = new List<string>();
        foreach (var dup in actions.GroupBy(a => a.Id).Where(g => g.Count() > 1))
            problems.Add($"Identifiant en double : {dup.Key}");
        foreach (var a in actions)
        {
            if (string.IsNullOrWhiteSpace(a.Title) || string.IsNullOrWhiteSpace(a.Description))
                problems.Add($"{a.Id} : titre ou description manquant");
            if (a.Risk == RiskLevel.Sensible && a.Confirmation is null)
                problems.Add($"{a.Id} : action sensible sans message de confirmation");
            if (a.Undo is null && a.UndoConfirmation is not null)
                problems.Add($"{a.Id} : confirmation d'annulation sans action d'annulation");
        }
        return problems;
    }
}
