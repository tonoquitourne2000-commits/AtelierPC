namespace AtelierPC.Core.Actions;

/// <summary>Identifiants stables des actions (utilisés par l'interface et le journal).</summary>
public static class ActionIds
{
    // Préparation
    public const string StandardPreparation = "preparation-standard";
    public const string InstallSoftware = "logiciels-installer";
    public const string WindowsUpdate = "windows-update";
    public const string WingetUpgrade = "winget-mettre-a-jour";
    public const string DefenderUpdate = "defender-mettre-a-jour";
    public const string Office = "office";
    public const string InstallWinget = "winget-installer";

    // Maintenance
    public const string RepairWindows = "reparer-windows";
    public const string CleanWindows = "nettoyer-windows";
    public const string DiskCleanupTool = "nettoyage-de-disque";
    public const string ResetWindowsUpdate = "reinitialiser-windows-update";
    public const string RestartSpooler = "spouleur-redemarrer";
    public const string PurgeSpooler = "spouleur-vider";
    public const string PerformanceProfile = "performances-secteur";

    // Diagnostic
    public const string FullReport = "rapport-complet";
    public const string DiskHealth = "sante-disques";
    public const string NetworkTest = "test-reseau";
    public const string BatteryReports = "batterie-energie";
    public const string RecentErrors = "erreurs-recentes";
    public const string BitLockerStatus = "bitlocker-etat";
    public const string BitLockerKeys = "bitlocker-cles";

    // Récupération
    public const string LabModeOn = "mode-labo-activer";
    public const string LabModeOff = "mode-labo-desactiver";
    public const string DiskReadOnlyOnline = "disque-lecture-seule";
    public const string DiskOffline = "disque-hors-ligne";
    public const string DiskClearReadOnly = "disque-ecriture-autorisee";

    // Personnalisation
    public const string ClassicContextMenu = "clic-droit-classique";
    public const string TaskbarLeft = "barre-taches-gauche";
    public const string PhotoViewer = "visionneuse-photos";
    public const string F8BootMenu = "f8-demarrage";
    public const string EdgeQuiet = "edge-discret";
    public const string RestartExplorer = "redemarrer-explorateur";
}
