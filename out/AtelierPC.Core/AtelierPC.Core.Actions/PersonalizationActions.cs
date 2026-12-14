using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;
using AtelierPC.Core.Parsing;

namespace AtelierPC.Core.Actions;

public static class PersonalizationActions
{
	public const string ClassicMenuClsidKey = "HKCU\\Software\\Classes\\CLSID\\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";

	public const string ClassicMenuKey = "HKCU\\Software\\Classes\\CLSID\\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\\InprocServer32";

	public const string ExplorerAdvancedKey = "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced";

	public const string PhotoViewerAssocKey = "HKLM\\SOFTWARE\\Microsoft\\Windows Photo Viewer\\Capabilities\\FileAssociations";

	public const string EdgePolicyKey = "HKLM\\SOFTWARE\\Policies\\Microsoft\\Edge";

	public const string EdgeUpdatePolicyKey = "HKLM\\SOFTWARE\\Policies\\Microsoft\\EdgeUpdate";

	public static readonly string[] PhotoExtensions = new string[8] { ".jpg", ".jpeg", ".jpe", ".jfif", ".png", ".bmp", ".dib", ".gif" };

	public const string UserScopeNote = "S'applique au compte Windows en cours";

	public static IEnumerable<ActionDefinition> Create()
	{
		yield return new ActionDefinition
		{
			Id = "clic-droit-classique",
			Title = "Clic droit classique",
			Description = "Windows 11 : affiche directement le menu du clic droit complet, comme sous Windows 10, sans passer par « Afficher plus d'options ».",
			Page = AppPage.Personnalisation,
			Risk = RiskLevel.ModifieLeSysteme,
			RunLabel = "Activer",
			Note = "S'applique au compte Windows en cours · visible après redémarrage de l'Explorateur",
			Run = async (ActionContext ctx) => (await WindowsOps.RegAddEmptyDefault(ctx, "HKCU\\Software\\Classes\\CLSID\\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\\InprocServer32").ConfigureAwait(continueOnCapturedContext: false)) ? ActionResult.Ok("Clic droit classique activé. Redémarrez l'Explorateur pour le voir.") : ActionResult.Failed("Le Registre a refusé la modification."),
			Undo = RemoveClassicMenu,
			UndoLabel = "Menu Windows 11",
			ReadState = async (ActionContext ctx) => (await WindowsOps.RegKeyExists(ctx, "HKCU\\Software\\Classes\\CLSID\\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\\InprocServer32").ConfigureAwait(continueOnCapturedContext: false)) ? "Classique" : "Windows 11"
		};
		yield return new ActionDefinition
		{
			Id = "barre-taches-gauche",
			Title = "Barre des tâches à gauche",
			Description = "Windows 11 : aligne le bouton Démarrer et les icônes à gauche, comme sous Windows 10.",
			Page = AppPage.Personnalisation,
			Risk = RiskLevel.ModifieLeSysteme,
			RunLabel = "Aligner à gauche",
			Note = "S'applique au compte Windows en cours",
			Run = async (ActionContext ctx) => (await WindowsOps.RegAddDword(ctx, "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "TaskbarAl", 0u).ConfigureAwait(continueOnCapturedContext: false)) ? ActionResult.Ok("Barre des tâches alignée à gauche.") : ActionResult.Failed("Le Registre a refusé la modification."),
			Undo = async (ActionContext ctx) => (await WindowsOps.RegAddDword(ctx, "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "TaskbarAl", 1u).ConfigureAwait(continueOnCapturedContext: false)) ? ActionResult.Ok("Barre des tâches recentrée.") : ActionResult.Failed("Le Registre a refusé la modification."),
			UndoLabel = "Centrer",
			ReadState = async (ActionContext ctx) => (await WindowsOps.RegQueryDword(ctx, "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "TaskbarAl").ConfigureAwait(continueOnCapturedContext: false) == 0) ? "À gauche" : "Centrée"
		};
		yield return new ActionDefinition
		{
			Id = "visionneuse-photos",
			Title = "Ancienne visionneuse de photos",
			Description = "Réactive la Visionneuse de photos Windows pour JPG, PNG, GIF et BMP, puis ouvre les applications par défaut pour la choisir. L'appli Photos reste installée.",
			Page = AppPage.Personnalisation,
			Risk = RiskLevel.ModifieLeSysteme,
			RunLabel = "Réactiver",
			Run = EnablePhotoViewer,
			Undo = DisablePhotoViewer,
			UndoLabel = "Retirer",
			ReadState = async (ActionContext ctx) => (await WindowsOps.RegQueryString(ctx, "HKLM\\SOFTWARE\\Microsoft\\Windows Photo Viewer\\Capabilities\\FileAssociations", ".jpg").ConfigureAwait(continueOnCapturedContext: false) != null) ? "Disponible" : "Non disponible"
		};
		yield return new ActionDefinition
		{
			Id = "f8-demarrage",
			Title = "Touche F8 au démarrage",
			Description = "Réactive le menu de démarrage avancé accessible par F8 (mode sans échec). Le démarrage peut être un peu plus lent.",
			Page = AppPage.Personnalisation,
			Risk = RiskLevel.ModifieLeSysteme,
			RunLabel = "Activer F8",
			Run = (ActionContext ctx) => SetBootMenuPolicy(ctx, "Legacy"),
			Undo = (ActionContext ctx) => SetBootMenuPolicy(ctx, "Standard"),
			UndoLabel = "Démarrage standard",
			ReadState = async (ActionContext ctx) =>
			{
				ProcessOutcome processOutcome = await ctx.Read(ctx.Tools.Sys32("bcdedit.exe"), "/enum", "{current}").ConfigureAwait(continueOnCapturedContext: false);
				return (processOutcome.ExitCode != 0) ? null : (WindowsOutputParsers.ParseBootMenuPolicy(processOutcome.Text).Equals("Legacy", StringComparison.OrdinalIgnoreCase) ? "F8 actif" : "Standard");
			}
		};
		yield return new ActionDefinition
		{
			Id = "edge-discret",
			Title = "Microsoft Edge discret",
			Description = "Empêche Edge de se précharger au démarrage, de tourner en arrière-plan, d'afficher son assistant de premier lancement et de recréer son raccourci. Edge n'est pas désinstallé.",
			Page = AppPage.Personnalisation,
			Risk = RiskLevel.ModifieLeSysteme,
			RunLabel = "Appliquer",
			Run = EnableEdgeQuiet,
			Undo = DisableEdgeQuiet,
			UndoLabel = "Rétablir",
			ReadState = async (ActionContext ctx) => (await WindowsOps.RegQueryDword(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Edge", "StartupBoostEnabled").ConfigureAwait(continueOnCapturedContext: false) == 0) ? "Appliqué" : "Par défaut"
		};
		yield return new ActionDefinition
		{
			Id = "redemarrer-explorateur",
			Title = "Redémarrer l'Explorateur",
			Description = "Applique les changements de clic droit et de barre des tâches. Les fenêtres de l'Explorateur ouvertes seront fermées.",
			Page = AppPage.Personnalisation,
			Risk = RiskLevel.ModifieLeSysteme,
			RunLabel = "Redémarrer",
			Confirmation = "Les fenêtres de l'Explorateur seront fermées. Attendez la fin des copies de fichiers en cours. Continuer ?",
			Run = async (ActionContext ctx) => (await ctx.RunScript("RestartExplorer.ps1").ConfigureAwait(continueOnCapturedContext: false)).ToActionResult("Explorateur")
		};
	}

	public static async Task<ActionResult> RemoveClassicMenu(ActionContext ctx)
	{
		if (!(await WindowsOps.RegDeleteKey(ctx, "HKCU\\Software\\Classes\\CLSID\\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\\InprocServer32").ConfigureAwait(continueOnCapturedContext: false)))
		{
			return ActionResult.Failed("Le Registre a refusé la modification.");
		}
		if (!ctx.Simulation)
		{
			ProcessOutcome processOutcome = await ctx.Read(ctx.Tools.Sys32("reg.exe"), "query", "HKCU\\Software\\Classes\\CLSID\\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}", "/s").ConfigureAwait(continueOnCapturedContext: false);
			if (processOutcome.ExitCode == 0 && IsEmptyRegQuery(processOutcome.Lines, "HKCU\\Software\\Classes\\CLSID\\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}"))
			{
				await WindowsOps.RegDeleteKey(ctx, "HKCU\\Software\\Classes\\CLSID\\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}").ConfigureAwait(continueOnCapturedContext: false);
			}
			else if (processOutcome.ExitCode == 0)
			{
				ctx.Info("La clé CLSID contient d'autres données personnalisées : elle a été conservée.");
			}
		}
		return ActionResult.Ok("Menu du clic droit de Windows 11 rétabli. Redémarrez l'Explorateur pour le voir.");
	}

	public static bool IsEmptyRegQuery(IReadOnlyList<string> lines, string key)
	{
		string shortKey = key.Replace("HKCU\\", "HKEY_CURRENT_USER\\", StringComparison.OrdinalIgnoreCase).Replace("HKLM\\", "HKEY_LOCAL_MACHINE\\", StringComparison.OrdinalIgnoreCase);
		return (from l in lines
			select l.Trim() into l
			where l.Length > 0
			select l).All((string l) => l.Equals(shortKey, StringComparison.OrdinalIgnoreCase) || l.Equals(key, StringComparison.OrdinalIgnoreCase));
	}

	public static async Task<ActionResult> EnablePhotoViewer(ActionContext ctx)
	{
		List<(bool, string)> checks = new List<(bool, string)>();
		string[] photoExtensions = PhotoExtensions;
		foreach (string ext in photoExtensions)
		{
			List<(bool, string)> list = checks;
			list.Add((await WindowsOps.RegAddString(ctx, "HKLM\\SOFTWARE\\Microsoft\\Windows Photo Viewer\\Capabilities\\FileAssociations", ext, "PhotoViewer.FileAssoc.Tiff").ConfigureAwait(continueOnCapturedContext: false), ext));
		}
		ActionResult r = WindowsOps.Summarize(checks, "Visionneuse de photos réactivée : choisissez-la dans la fenêtre « Applications par défaut ».");
		if (r.Status == ActionStatus.Reussi)
		{
			await ctx.OpenInShell("ms-settings:defaultapps").ConfigureAwait(continueOnCapturedContext: false);
		}
		return r;
	}

	public static async Task<ActionResult> DisablePhotoViewer(ActionContext ctx)
	{
		List<(bool, string)> checks = new List<(bool, string)>();
		string[] photoExtensions = PhotoExtensions;
		foreach (string ext in photoExtensions)
		{
			List<(bool, string)> list = checks;
			list.Add((await WindowsOps.RegDeleteValue(ctx, "HKLM\\SOFTWARE\\Microsoft\\Windows Photo Viewer\\Capabilities\\FileAssociations", ext).ConfigureAwait(continueOnCapturedContext: false), ext));
		}
		return WindowsOps.Summarize(checks, "Visionneuse de photos retirée des formats JPG, PNG, GIF et BMP.");
	}

	public static async Task<ActionResult> SetBootMenuPolicy(ActionContext ctx, string policy)
	{
		if ((await ctx.Exec(ctx.Tools.Sys32("bcdedit.exe"), "/set", "{current}", "bootmenupolicy", policy).ConfigureAwait(continueOnCapturedContext: false)).ExitCode != 0)
		{
			return ActionResult.Failed("bcdedit a refusé la modification (BitLocker ou démarrage sécurisé peuvent le bloquer).");
		}
		return ActionResult.Ok((policy == "Legacy") ? "F8 activé : appuyez plusieurs fois sur F8 au prochain démarrage." : "Démarrage standard de Windows rétabli.");
	}

	public static async Task<ActionResult> EnableEdgeQuiet(ActionContext ctx)
	{
		return WindowsOps.Summarize(new List<(bool, string)>
		{
			(await WindowsOps.RegAddDword(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Edge", "StartupBoostEnabled", 0u).ConfigureAwait(continueOnCapturedContext: false), "préchargement"),
			(await WindowsOps.RegAddDword(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Edge", "BackgroundModeEnabled", 0u).ConfigureAwait(continueOnCapturedContext: false), "arrière-plan"),
			(await WindowsOps.RegAddDword(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Edge", "HideFirstRunExperience", 1u).ConfigureAwait(continueOnCapturedContext: false), "premier lancement"),
			(await WindowsOps.RegAddDword(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\EdgeUpdate", "CreateDesktopShortcutDefault", 0u).ConfigureAwait(continueOnCapturedContext: false), "raccourci")
		}, "Edge rendu discret. Pris en compte au prochain lancement d'Edge.");
	}

	public static async Task<ActionResult> DisableEdgeQuiet(ActionContext ctx)
	{
		return WindowsOps.Summarize(new List<(bool, string)>
		{
			(await WindowsOps.RegDeleteValue(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Edge", "StartupBoostEnabled").ConfigureAwait(continueOnCapturedContext: false), "préchargement"),
			(await WindowsOps.RegDeleteValue(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Edge", "BackgroundModeEnabled").ConfigureAwait(continueOnCapturedContext: false), "arrière-plan"),
			(await WindowsOps.RegDeleteValue(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\Edge", "HideFirstRunExperience").ConfigureAwait(continueOnCapturedContext: false), "premier lancement"),
			(await WindowsOps.RegDeleteValue(ctx, "HKLM\\SOFTWARE\\Policies\\Microsoft\\EdgeUpdate", "CreateDesktopShortcutDefault").ConfigureAwait(continueOnCapturedContext: false), "raccourci")
		}, "Réglages d'Edge rétablis.");
	}
}
