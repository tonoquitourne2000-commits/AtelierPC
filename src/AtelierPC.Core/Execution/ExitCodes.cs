using AtelierPC.Core.Model;

namespace AtelierPC.Core.Execution;

/// <summary>
/// Interprétation des codes de sortie. Chaque outil a ses conventions :
/// un code différent de 0 n'est pas toujours une erreur.
/// </summary>
public enum RobocopyOutcome
{
    NothingToCopy,
    Success,
    /// <summary>Des fichiers n'ont pas pu être copiés (illisibles, refusés).</summary>
    Partial,
    Fatal,
}

public static class ExitCodes
{
    /// <summary>Robocopy : 0 rien à copier, 1 à 7 succès, 8 à 15 copie partielle, 16 et plus erreur grave.</summary>
    public static RobocopyOutcome Robocopy(int code) => code switch
    {
        0 => RobocopyOutcome.NothingToCopy,
        > 0 and < 8 => RobocopyOutcome.Success,
        >= 8 and < 16 => RobocopyOutcome.Partial,
        _ => RobocopyOutcome.Fatal,
    };

    public const int RebootRequired = 3010;
    public const int RebootInitiated = 1641;

    // Codes winget (APPINSTALLER_CLI_ERROR_*), exprimés en entier signé.
    public const int WingetUpdateNotApplicable = unchecked((int)0x8A15002B);
    /// <summary>Aucun installateur ne convient (ex. aucun installateur dans la langue demandée).</summary>
    public const int WingetNoApplicableInstaller = unchecked((int)0x8A150010);
    public const int WingetAlreadyInstalled = unchecked((int)0x8A150061);
    public const int WingetNoApplicationsFound = unchecked((int)0x8A150014);
    public const int WingetRebootRequiredToFinish = unchecked((int)0x8A150109);

    public static string Hex(int code) => $"0x{unchecked((uint)code):X8}";

    public static string Describe(int code) => code is >= 0 and < 100000 ? code.ToString() : $"{code} ({Hex(code)})";

    /// <summary>Code générique d'un installateur ou d'une commande système.</summary>
    public static ActionResult Generic(int code, string what) => code switch
    {
        0 => ActionResult.Ok($"{what} : terminé."),
        RebootRequired or RebootInitiated => ActionResult.Ok($"{what} : terminé, redémarrage nécessaire.", reboot: true),
        _ => ActionResult.Failed($"{what} : échec (code {Describe(code)})."),
    };

    /// <summary>winget install / upgrade d'un paquet.</summary>
    public static ActionResult WingetPackage(int code, string name) => code switch
    {
        0 => ActionResult.Ok($"{name} : installé ou mis à jour."),
        WingetAlreadyInstalled => ActionResult.Ok($"{name} : déjà installé."),
        WingetUpdateNotApplicable => ActionResult.Ok($"{name} : déjà à jour."),
        WingetRebootRequiredToFinish or RebootRequired => ActionResult.Ok($"{name} : installé, redémarrage nécessaire.", reboot: true),
        WingetNoApplicationsFound => ActionResult.Failed($"{name} : paquet introuvable dans winget (vérifiez l'identifiant dans les paramètres)."),
        _ => ActionResult.Failed($"{name} : échec de winget (code {Describe(code)})."),
    };

    /// <summary>winget upgrade --all : un échec partiel n'est qu'un avertissement.</summary>
    public static ActionResult WingetUpgradeAll(int code) => code switch
    {
        0 => ActionResult.Ok("Logiciels mis à jour avec winget."),
        WingetUpdateNotApplicable => ActionResult.Ok("winget : aucun logiciel à mettre à jour."),
        WingetNoApplicationsFound => ActionResult.Ok("winget : aucun logiciel à mettre à jour."),
        WingetRebootRequiredToFinish or RebootRequired => ActionResult.Ok("Logiciels mis à jour, redémarrage nécessaire.", reboot: true),
        _ => ActionResult.Warning($"winget : certains logiciels n'ont pas pu être mis à jour (code {Describe(code)}). Voir le journal."),
    };

    public static ActionResult Dism(int code, string step) => code switch
    {
        0 => ActionResult.Ok($"{step} : terminé."),
        RebootRequired => ActionResult.Ok($"{step} : terminé, redémarrage nécessaire.", reboot: true),
        _ => ActionResult.Failed($"{step} : échec (code {Describe(code)}). Détails dans C:\\Windows\\Logs\\DISM\\dism.log."),
    };

    /// <summary>SFC n'a pas de codes documentés fiables : 0 = aucune anomalie, sinon on invite à lire le journal CBS.</summary>
    public static ActionResult Sfc(int code) => code == 0
        ? ActionResult.Ok("SFC : aucune violation d'intégrité ou fichiers réparés.")
        : ActionResult.Warning($"SFC : terminé avec le code {Describe(code)}. Consultez C:\\Windows\\Logs\\CBS\\CBS.log.");
}
