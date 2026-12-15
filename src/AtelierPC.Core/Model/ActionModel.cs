using AtelierPC.Core.Execution;

namespace AtelierPC.Core.Model;

/// <summary>Pages de l'application où une action peut apparaître.</summary>
public enum AppPage
{
    Accueil,
    Preparation,
    Maintenance,
    Diagnostic,
    Recuperation,
    Personnalisation,
    /// <summary>Tests et benchmarks.</summary>
    Tests,
}

/// <summary>Niveau de risque affiché sur la carte d'une action.</summary>
public enum RiskLevel
{
    /// <summary>Lecture seule : ne modifie rien.</summary>
    SansRisque,
    /// <summary>Modifie le système de façon courante.</summary>
    ModifieLeSysteme,
    /// <summary>Peut avoir des conséquences : confirmation obligatoire.</summary>
    Sensible,
}

public enum ActionStatus
{
    Reussi,
    ReussiAvecAvertissements,
    Echec,
    Annule,
}

/// <summary>Résultat d'une action, affiché à l'utilisateur et écrit dans le journal.</summary>
public sealed record ActionResult(ActionStatus Status, string Message, bool RebootRequired = false)
{
    /// <summary>Données à présenter à l'interface (ex. clés BitLocker). Jamais journalisées.</summary>
    public object? Data { get; init; }

    /// <summary>Fichier ou dossier produit par l'action (rapport), à proposer à l'ouverture.</summary>
    public string? OutputPath { get; init; }

    public static ActionResult Ok(string message, bool reboot = false) => new(ActionStatus.Reussi, message, reboot);
    public static ActionResult Warning(string message, bool reboot = false) => new(ActionStatus.ReussiAvecAvertissements, message, reboot);
    public static ActionResult Failed(string message) => new(ActionStatus.Echec, message);
    public static ActionResult Cancelled() => new(ActionStatus.Annule, "Opération annulée.");

    /// <summary>Combine deux résultats : le plus mauvais statut l'emporte.</summary>
    public static ActionResult Combine(IEnumerable<ActionResult> results, string okMessage)
    {
        var list = results.ToList();
        if (list.Count == 0) return Ok(okMessage);
        bool reboot = list.Any(r => r.RebootRequired);
        if (list.Any(r => r.Status == ActionStatus.Annule)) return Cancelled() with { RebootRequired = reboot };
        var failures = list.Where(r => r.Status == ActionStatus.Echec).ToList();
        if (failures.Count > 0)
            return new ActionResult(ActionStatus.Echec, string.Join(" ", failures.Select(f => f.Message)), reboot);
        var warnings = list.Where(r => r.Status == ActionStatus.ReussiAvecAvertissements).ToList();
        if (warnings.Count > 0)
            return new ActionResult(ActionStatus.ReussiAvecAvertissements, string.Join(" ", warnings.Select(w => w.Message)), reboot);
        return Ok(okMessage, reboot);
    }
}

/// <summary>Progression signalée pendant une action.</summary>
public sealed record ProgressInfo(string Step, double? Percent = null);

/// <summary>
/// Fiche d'une action : tout ce qu'il faut pour l'afficher, la confirmer, l'exécuter
/// et, si possible, l'annuler. Les écrans sont générés à partir de ces fiches.
/// </summary>
public sealed class ActionDefinition
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required AppPage Page { get; init; }
    public required RiskLevel Risk { get; init; }
    public required Func<ActionContext, Task<ActionResult>> Run { get; init; }

    /// <summary>Texte du bouton principal (par défaut « Exécuter »).</summary>
    public string RunLabel { get; init; } = "Exécuter";

    /// <summary>Message de confirmation. Obligatoire pour une action Sensible.</summary>
    public string? Confirmation { get; init; }

    public bool NeedsInternet { get; init; }

    /// <summary>Arrêt immédiat possible à tout moment (sans danger, ex. mesure ou lecture).</summary>
    public bool Cancellable { get; init; }

    /// <summary>
    /// Aucun arrêt possible, même entre deux étapes (ex. mode labo : un état à moitié appliqué serait pire).
    /// Les autres actions s'arrêtent après la commande en cours, ou de force sur demande confirmée.
    /// </summary>
    public bool Uninterruptible { get; init; }

    public string? EstimatedDuration { get; init; }

    /// <summary>Action inverse, si l'action est réversible.</summary>
    public Func<ActionContext, Task<ActionResult>>? Undo { get; init; }
    public string UndoLabel { get; init; } = "Annuler";
    public string? UndoConfirmation { get; init; }

    /// <summary>Lit l'état actuel à afficher sur la carte (ex. « Activé »). Lecture seule.</summary>
    public Func<ActionContext, Task<string?>>? ReadState { get; init; }

    /// <summary>Demande une saisie particulière à l'interface avant l'exécution.</summary>
    public ActionInputKind Input { get; init; } = ActionInputKind.None;

    /// <summary>Texte additionnel affiché sous la description (ex. « Redémarrage conseillé »).</summary>
    public string? Note { get; init; }

    /// <summary>Action déclenchée depuis un écran dédié (liste, bouton) et non affichée comme carte.</summary>
    public bool HiddenFromCards { get; init; }

    public bool NeedsConfirmation => Risk == RiskLevel.Sensible || Confirmation is not null;
}

/// <summary>Saisies spécifiques que l'interface doit collecter avant l'exécution.</summary>
public enum ActionInputKind
{
    None,
    /// <summary>Choix de l'édition Office, saisie de la clé, option « activer seulement ».</summary>
    Office,
    /// <summary>Choix des logiciels du catalogue à installer.</summary>
    SoftwareSelection,
    /// <summary>Choix d'un disque (Récupération).</summary>
    Disk,
    /// <summary>Dossier source à sauver et dossier de destination.</summary>
    FolderPair,
}
