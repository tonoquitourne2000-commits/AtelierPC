using AtelierPC.Core.Model;

namespace AtelierPC.Core.Execution;

public static class ExitCodes
{
	public const int RebootRequired = 3010;

	public const int RebootInitiated = 1641;

	public const int WingetUpdateNotApplicable = -1978335189;

	public const int WingetNoApplicableInstaller = -1978335216;

	public const int WingetAlreadyInstalled = -1978335135;

	public const int WingetNoApplicationsFound = -1978335212;

	public const int WingetRebootRequiredToFinish = -1978334967;

	public static RobocopyOutcome Robocopy(int code)
	{
		switch (code)
		{
		case 0:
			return RobocopyOutcome.NothingToCopy;
		case 1:
		case 2:
		case 3:
		case 4:
		case 5:
		case 6:
		case 7:
			return RobocopyOutcome.Success;
		case 8:
		case 9:
		case 10:
		case 11:
		case 12:
		case 13:
		case 14:
		case 15:
			return RobocopyOutcome.Partial;
		default:
			return RobocopyOutcome.Fatal;
		}
	}

	public static string Hex(int code)
	{
		return $"0x{(uint)code:X8}";
	}

	public static string Describe(int code)
	{
		if (code < 0 || code >= 100000)
		{
			return $"{code} ({Hex(code)})";
		}
		return code.ToString();
	}

	public static ActionResult Generic(int code, string what)
	{
		switch (code)
		{
		case 0:
			return ActionResult.Ok(what + " : terminé.");
		case 1641:
		case 3010:
			return ActionResult.Ok(what + " : terminé, redémarrage nécessaire.", reboot: true);
		default:
			return ActionResult.Failed(what + " : échec (code " + Describe(code) + ").");
		}
	}

	public static ActionResult WingetPackage(int code, string name)
	{
		switch (code)
		{
		case 0:
			return ActionResult.Ok(name + " : installé ou mis à jour.");
		case -1978335135:
			return ActionResult.Ok(name + " : déjà installé.");
		case -1978335189:
			return ActionResult.Ok(name + " : déjà à jour.");
		case -1978334967:
		case 3010:
			return ActionResult.Ok(name + " : installé, redémarrage nécessaire.", reboot: true);
		case -1978335212:
			return ActionResult.Failed(name + " : paquet introuvable dans winget (vérifiez l'identifiant dans les paramètres).");
		default:
			return ActionResult.Failed(name + " : échec de winget (code " + Describe(code) + ").");
		}
	}

	public static ActionResult WingetUpgradeAll(int code)
	{
		switch (code)
		{
		case 0:
			return ActionResult.Ok("Logiciels mis à jour avec winget.");
		case -1978335189:
			return ActionResult.Ok("winget : aucun logiciel à mettre à jour.");
		case -1978335212:
			return ActionResult.Ok("winget : aucun logiciel à mettre à jour.");
		case -1978334967:
		case 3010:
			return ActionResult.Ok("Logiciels mis à jour, redémarrage nécessaire.", reboot: true);
		default:
			return ActionResult.Warning("winget : certains logiciels n'ont pas pu être mis à jour (code " + Describe(code) + "). Voir le journal.");
		}
	}

	public static ActionResult Dism(int code, string step)
	{
		return code switch
		{
			0 => ActionResult.Ok(step + " : terminé."), 
			3010 => ActionResult.Ok(step + " : terminé, redémarrage nécessaire.", reboot: true), 
			_ => ActionResult.Failed(step + " : échec (code " + Describe(code) + "). Détails dans C:\\Windows\\Logs\\DISM\\dism.log."), 
		};
	}

	public static ActionResult Sfc(int code)
	{
		if (code != 0)
		{
			return ActionResult.Warning("SFC : terminé avec le code " + Describe(code) + ". Consultez C:\\Windows\\Logs\\CBS\\CBS.log.");
		}
		return ActionResult.Ok("SFC : aucune violation d'intégrité ou fichiers réparés.");
	}
}
