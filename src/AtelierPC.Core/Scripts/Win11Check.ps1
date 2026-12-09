# AtelierPC - Compatibilité Windows 11 et version cible (lecture seule).
# Sortie : une ligne « @@JSON|{...} ». Aucune information n'est modifiée.
$ErrorActionPreference = 'SilentlyContinue'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

function Try-Get([scriptblock]$Block) { try { & $Block } catch { $null } }

$r = [ordered]@{}
$os = Try-Get { Get-CimInstance Win32_OperatingSystem }
$cv = Try-Get { Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' }
if ($os) { $r.build = [int]$os.BuildNumber; $r.isWindows11 = ([int]$os.BuildNumber -ge 22000); $r.osCaption = "$($os.Caption)" }
if ($cv) {
    $r.ubr = [int]$cv.UBR
    $r.displayVersion = if ($cv.DisplayVersion) { "$($cv.DisplayVersion)" } else { "$($cv.ReleaseId)" }
    $r.edition = "$($cv.EditionID)"
}

# Microprogramme et démarrage sécurisé
$r.uefi = ("$env:firmware_type" -eq 'UEFI')
try { $r.secureBootEnabled = [bool](Confirm-SecureBootUEFI -ErrorAction Stop); $r.secureBootCapable = $true }
catch { $r.secureBootEnabled = $false; $r.secureBootCapable = $r.uefi }

# Puce TPM
$tpm = Try-Get { Get-CimInstance -Namespace 'root\cimv2\Security\MicrosoftTpm' -ClassName Win32_Tpm }
$r.tpmPresent = [bool]$tpm
if ($tpm) {
    $r.tpmVersion = ("$($tpm.SpecVersion)" -split ',')[0].Trim()
    $r.tpmEnabled = [bool]$tpm.IsEnabled_InitialValue
}

# Processeur, mémoire, disque système
$cpu = Try-Get { Get-CimInstance Win32_Processor | Select-Object -First 1 }
if ($cpu) { $r.cpuName = "$($cpu.Name)".Trim(); $r.cpuCores = [int]$cpu.NumberOfCores; $r.cpuMhz = [int]$cpu.MaxClockSpeed; $r.cpu64 = ([int]$cpu.AddressWidth -eq 64) }
$cs = Try-Get { Get-CimInstance Win32_ComputerSystem }
if ($cs) { $r.ramGb = [math]::Round($cs.TotalPhysicalMemory / 1GB, 1) }
$vol = Try-Get { Get-Volume -DriveLetter $env:SystemDrive.TrimEnd(':') }
if ($vol) { $r.systemDriveGb = [math]::Round($vol.Size / 1GB, 1); $r.systemFreeGb = [math]::Round($vol.SizeRemaining / 1GB, 1) }

# Évaluation faite par Windows lui-même (si l'outil de compatibilité a déjà tourné)
$appraiser = @()
$base = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\TargetVersionUpgradeExperienceIndicators'
foreach ($k in (Try-Get { Get-ChildItem -LiteralPath $base })) {
    $p = Try-Get { Get-ItemProperty -LiteralPath $k.PSPath }
    if ($p -and ($p.UpgEx -or $p.RedReason)) {
        $appraiser += [ordered]@{ target = $k.PSChildName; upgEx = "$($p.UpgEx)"; redReason = "$($p.RedReason)" }
    }
}
$r.appraiser = $appraiser

# Version cible déjà configurée (stratégie Windows Update)
$pol = Try-Get { Get-ItemProperty 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate' }
if ($pol) {
    $r.policyTargetEnabled = [int]$pol.TargetReleaseVersion
    $r.policyProductVersion = "$($pol.ProductVersion)"
    $r.policyTargetVersion = "$($pol.TargetReleaseVersionInfo)"
}

'@@JSON|' + (ConvertTo-Json -InputObject $r -Compress -Depth 4)
