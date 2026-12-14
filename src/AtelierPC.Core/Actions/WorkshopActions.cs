using System;
using System.Collections.Generic;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;

namespace AtelierPC.Core.Actions;

public static class WorkshopActions
{
    public static IEnumerable<ActionDefinition> Create()
    {
        yield return Card("Block", "Bloquer les connexions sortantes", "Le blocage affecte aussi le réseau local. Ne bloquez pas votre outil d’assistance à distance.");
        yield return Card("Allow", "Retirer le blocage", "Retirer uniquement la règle de sortie AtelierPC pour cette application et ce type de connexion ?");
        yield return Card("Dns", "Appliquer les DNS", "Changer de DNS peut interrompre la connexion et confie les requêtes au fournisseur choisi. L’état initial sera sauvegardé.");
        yield return Card("Auto", "DNS automatiques", "Revenir aux serveurs DNS fournis automatiquement sur cette carte ?");
        yield return Card("Restore", "Restaurer les DNS", "Rétablir les réglages DNS d’origine de cette interface ?");
        yield return Card("Pause", "Suspendre Windows Update", "Les correctifs de sécurité peuvent être retardés. Windows ou une stratégie d’entreprise peut ignorer cette demande.");
        yield return Card("Resume", "Reprendre Windows Update", "Effacer les dates de pause, y compris celles établies depuis Windows ? Des mises à jour pourront reprendre.");
        yield return Card("Privacy", "Confidentialité renforcée", "Limiter l’identifiant publicitaire, les demandes de commentaires et la publication des activités sur tout le poste ?");
        yield return Card("UndoPrivacy", "Restaurer la confidentialité", "Rétablir les quatre réglages sauvegardés sur ce PC ?");
    }

    private static ActionDefinition Card(string operation, string title, string notice)
    {
        return new ActionDefinition
        {
            Id = "atelier-" + operation.ToLowerInvariant(),
            Title = title,
            Description = notice,
            RunLabel = title,
            Page = AppPage.Personnalisation,
            HiddenFromCards = true,
            Risk = RiskLevel.Sensible,
            Confirmation = notice,
            Run = async (ActionContext ctx) =>
            {
                var workshop = ctx.Inputs.Workshop;
                if (workshop?.Operation != operation)
                {
                    return ActionResult.Failed("Paramètres manquants.");
                }
                ScriptRunResult scriptRunResult = await ctx.RunScript("Workshop.ps1", workshop.Arguments(), readOnly: false, null, TimeSpan.FromSeconds(60L));
                return (!scriptRunResult.Outcome.Simulated && scriptRunResult.Result == null) ? ActionResult.Failed("Windows n’a pas confirmé le résultat. Vérifiez le journal.") : scriptRunResult.ToActionResult(title);
            }
        };
    }
}
