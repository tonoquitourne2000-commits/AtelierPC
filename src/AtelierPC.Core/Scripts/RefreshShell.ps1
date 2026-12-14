# AtelierPC - Demande à l'Explorateur de relire les icônes du bureau et les options d'affichage,
# sans le fermer (SHChangeNotify + message WM_SETTINGCHANGE). Aucune donnée n'est modifiée.
$ErrorActionPreference = 'Stop'
try {
    Add-Type -Namespace AtelierPC -Name Shell -MemberDefinition @'
[DllImport("shell32.dll")] public static extern void SHChangeNotify(int eventId, uint flags, System.IntPtr item1, System.IntPtr item2);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern System.IntPtr SendMessageTimeout(System.IntPtr hWnd, uint msg, System.UIntPtr wParam, string lParam, uint flags, uint timeout, out System.UIntPtr result);
'@
    [AtelierPC.Shell]::SHChangeNotify(0x08000000, 0x1000, [IntPtr]::Zero, [IntPtr]::Zero)
    $r = [UIntPtr]::Zero
    [void][AtelierPC.Shell]::SendMessageTimeout([IntPtr]0xffff, 0x001A, [UIntPtr]::Zero, 'Environment', 2, 3000, [ref]$r)
    '@@RESULT|OK|NOREBOOT|Affichage de l''Explorateur actualisé.'
} catch {
    '@@RESULT|WARN|NOREBOOT|Actualisation automatique impossible : appuyez sur F5 sur le bureau.'
}
