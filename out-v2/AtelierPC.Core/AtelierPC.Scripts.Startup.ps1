# AtelierPC - Programmes lancés au démarrage.
# -Mode list : une ligne « @@JSON|[...] » (lecture seule).
# -Mode set  : active ou désactive une entrée comme le Gestionnaire des tâches (clé StartupApproved),
#              sans supprimer la commande : l'opération est toujours réversible.
param(
    [ValidateSet('list', 'set')][string]$Mode = 'list',
    [string]$Location = '',
    [string]$Name = '',
    [ValidateSet('0', '1')][string]$Enable = '1'
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

$approvedBase = 'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved'
# Emplacement -> (ruche, clé Run ou dossier, sous-clé StartupApproved)
$locations = [ordered]@{
    'HKCU_Run'       = @{ Hive = 'HKCU'; Run = 'Software\Microsoft\Windows\CurrentVersion\Run'; Approved = 'Run'; Label = 'Registre (utilisateur)' }
    'HKLM_Run'       = @{ Hive = 'HKLM'; Run = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Run'; Approved = 'Run'; Label = 'Registre (tous les utilisateurs)' }
    'HKLM_Run32'     = @{ Hive = 'HKLM'; Run = 'SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run'; Approved = 'Run32'; Label = 'Registre 32 bits (tous les utilisateurs)' }
    'User_Folder'    = @{ Hive = 'HKCU'; Folder = [Environment]::GetFolderPath('Startup'); Approved = 'StartupFolder'; Label = 'Dossier Démarrage (utilisateur)' }
    'Common_Folder'  = @{ Hive = 'HKLM'; Folder = [Environment]::GetFolderPath('CommonStartup'); Approved = 'StartupFolder'; Label = 'Dossier Démarrage (tous les utilisateurs)' }
}

function Get-ApprovedPath($loc) {
    $root = if ($loc.Hive -eq 'HKCU') { 'HKCU:\' } else { 'HKLM:\' }
    return $root + $approvedBase + '\' + $loc.Approved
}

function Test-Enabled($loc, $valueName) {
    # GetValue et non Get-ItemProperty -Name, qui interprète [ ] * ? comme des jokers.
    try {
        $key = Get-Item -LiteralPath (Get-ApprovedPath $loc) -ErrorAction Stop
        $bytes = $key.GetValue($valueName)
        if ($bytes -is [byte[]] -and $bytes.Length -gt 0) { return (($bytes[0] -band 1) -eq 0) }
    } catch { }
    return $true
}

if ($Mode -eq 'list') {
    $items = New-Object System.Collections.Generic.List[object]
    foreach ($id in $locations.Keys) {
        $loc = $locations[$id]
        if ($loc.Run) {
            $path = ($(if ($loc.Hive -eq 'HKCU') { 'HKCU:\' } else { 'HKLM:\' })) + $loc.Run
            if (-not (Test-Path -LiteralPath $path)) { continue }
            $key = Get-Item -LiteralPath $path
            foreach ($valueName in $key.GetValueNames()) {
                if (-not $valueName) { continue }
                $items.Add([ordered]@{
                    location = $id; locationLabel = $loc.Label; name = $valueName
                    command = "$($key.GetValue($valueName))"; enabled = (Test-Enabled $loc $valueName)
                })
            }
        } elseif ($loc.Folder -and (Test-Path -LiteralPath $loc.Folder)) {
            foreach ($f in (Get-ChildItem -LiteralPath $loc.Folder -File -Force -ErrorAction SilentlyContinue)) {
                if ($f.Name -ieq 'desktop.ini') { continue }
                $items.Add([ordered]@{
                    location = $id; locationLabel = $loc.Label; name = $f.Name
                    command = $f.FullName; enabled = (Test-Enabled $loc $f.Name)
                })
            }
        }
    }
    '@@JSON|' + (ConvertTo-Json -InputObject @($items) -Compress -Depth 3)
    exit 0
}

# --- Mode set ---
if (-not $locations.Contains($Location) -or -not $Name) {
    '@@ERROR|Entrée de démarrage invalide.'
    exit 1
}
$loc = $locations[$Location]
try {
    $approved = Get-ApprovedPath $loc
    if (-not (Test-Path -LiteralPath $approved)) { New-Item -Path $approved -Force | Out-Null }
    [byte[]]$data = New-Object byte[] 12
    if ($Enable -eq '1') {
        $data[0] = 2
    } else {
        $data[0] = 3
        [BitConverter]::GetBytes([DateTime]::UtcNow.ToFileTimeUtc()).CopyTo($data, 4)
    }
    Set-ItemProperty -LiteralPath $approved -Name $Name -Value $data -Type Binary
    $state = if ($Enable -eq '1') { 'activé' } else { 'désactivé' }
    "@@RESULT|OK|NOREBOOT|« $Name » $state au démarrage."
} catch {
    '@@ERROR|Modification impossible : ' + $_.Exception.Message
    exit 1
}
