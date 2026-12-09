# AtelierPC - Diagnostic complet du poste (lecture seule).
# Sortie : des lignes « @@STEP| » puis une ligne « @@JSON|{...} ».
# Chaque information est facultative : une erreur sur l'une n'empêche pas les autres.
$ErrorActionPreference = 'SilentlyContinue'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

function Try-Get([scriptblock]$Block) { try { & $Block } catch { $null } }
function Count-Events([hashtable]$Filter) {
    $n = Try-Get { @(Get-WinEvent -FilterHashtable $Filter -MaxEvents 500 -ErrorAction Stop).Count }
    if ($n -eq $null) { 0 } else { [int]$n }
}

$r = [ordered]@{}
$since = (Get-Date).AddDays(-30)

'@@STEP|Système'
$os = Try-Get { Get-CimInstance Win32_OperatingSystem }
$cv = Try-Get { Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' }
$cs = Try-Get { Get-CimInstance Win32_ComputerSystem }
if ($os) {
    $r.osCaption = "$($os.Caption)".Trim()
    $r.osBuild = [int]$os.BuildNumber
    $r.isWindows11 = ([int]$os.BuildNumber -ge 22000)
    $r.installDate = $os.InstallDate.ToString('yyyy-MM-dd')
    $r.uptimeHours = [math]::Round(((Get-Date) - $os.LastBootUpTime).TotalHours, 1)
}
if ($cv) {
    $r.osDisplayVersion = if ($cv.DisplayVersion) { "$($cv.DisplayVersion)" } else { "$($cv.ReleaseId)" }
    $r.osUbr = [int]$cv.UBR
}
if ($cs) {
    $r.manufacturer = "$($cs.Manufacturer)".Trim(); $r.model = "$($cs.Model)".Trim()
    $r.ramGb = [math]::Round($cs.TotalPhysicalMemory / 1GB, 1)
    $r.isLaptop = ([int]$cs.PCSystemType -eq 2)
}
$lic = Try-Get { Get-CimInstance SoftwareLicensingProduct -Filter "ApplicationId='55c92734-d682-4d71-983e-d6ec3f16059f' AND PartialProductKey IS NOT NULL" }
if ($lic) { $r.activated = [bool](@($lic) | Where-Object { $_.LicenseStatus -eq 1 }) }
$hf = Try-Get { Get-HotFix | Where-Object { $_.InstalledOn } | Sort-Object InstalledOn -Descending | Select-Object -First 1 }
if ($hf) { $r.lastUpdate = ([datetime]$hf.InstalledOn).ToString('yyyy-MM-dd') }
$plan = Try-Get { Get-CimInstance -Namespace 'root\cimv2\power' -ClassName Win32_PowerPlan -Filter 'IsActive=True' }
if ($plan) { $r.powerPlan = "$($plan.ElementName)" }

$pending = $false
if (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending') { $pending = $true }
if (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired') { $pending = $true }
$r.pendingReboot = $pending

'@@STEP|Sécurité'
$r.uefi = ("$env:firmware_type" -eq 'UEFI')
try { $r.secureBoot = [bool](Confirm-SecureBootUEFI -ErrorAction Stop) } catch { $r.secureBoot = $false }
$tpm = Try-Get { Get-CimInstance -Namespace 'root\cimv2\Security\MicrosoftTpm' -ClassName Win32_Tpm }
$r.tpmPresent = [bool]$tpm
if ($tpm) { $r.tpmVersion = ("$($tpm.SpecVersion)" -split ',')[0].Trim() }
$mp = Try-Get { Get-MpComputerStatus }
if ($mp) {
    $r.defenderRealtime = [bool]$mp.RealTimeProtectionEnabled
    $r.defenderSignatureAgeDays = [int]$mp.AntivirusSignatureAge
}
$av = Try-Get { Get-CimInstance -Namespace 'root\SecurityCenter2' -ClassName AntiVirusProduct }
$others = @()
foreach ($a in @($av)) {
    if (-not $a) { continue }
    # productState : l'octet du milieu vaut 0x10 ou 0x11 quand la protection est active.
    $enabled = (([int]$a.productState -shr 8) -band 0xFF) -in 0x10, 0x11
    if ("$($a.displayName)" -notmatch 'Windows Defender|Microsoft Defender') {
        $others += [ordered]@{ name = "$($a.displayName)"; enabled = $enabled }
    }
}
$r.otherAntivirus = $others
$fw = Try-Get { Get-NetFirewallProfile }
if ($fw) { $r.firewallOff = @($fw | Where-Object { -not $_.Enabled } | ForEach-Object { "$($_.Name)" }) }
$uac = Try-Get { (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System').EnableLUA }
if ($uac -ne $null) { $r.uacEnabled = ([int]$uac -ne 0) }
$enc = Try-Get { Get-CimInstance -Namespace 'root\cimv2\Security\MicrosoftVolumeEncryption' -ClassName Win32_EncryptableVolume -Filter "DriveLetter='$($env:SystemDrive)'" }
if ($enc) { $r.bitLockerProtection = [int]$enc.ProtectionStatus }
$sls = Try-Get { Get-CimInstance SoftwareLicensingService }
if ($sls) { $r.oemKeyPresent = [bool]("$($sls.OA3xOriginalProductKey)".Trim()) }

'@@STEP|Matériel'
$cpu = Try-Get { Get-CimInstance Win32_Processor | Select-Object -First 1 }
if ($cpu) {
    $r.cpuName = "$($cpu.Name)".Trim(); $r.cpuCores = [int]$cpu.NumberOfCores
    $r.cpuThreads = [int]$cpu.NumberOfLogicalProcessors; $r.cpuMaxMhz = [int]$cpu.MaxClockSpeed
}
$mods = @()
foreach ($m in @(Try-Get { Get-CimInstance Win32_PhysicalMemory })) {
    if (-not $m) { continue }
    $mods += [ordered]@{
        capacityGb = [math]::Round($m.Capacity / 1GB, 1); speedMhz = [int]$m.Speed
        manufacturer = "$($m.Manufacturer)".Trim(); partNumber = "$($m.PartNumber)".Trim(); slot = "$($m.DeviceLocator)".Trim()
    }
}
$r.ramModules = $mods
$arr = Try-Get { Get-CimInstance Win32_PhysicalMemoryArray | Select-Object -First 1 }
if ($arr) { $r.ramSlots = [int]$arr.MemoryDevices }
$gpus = @()
foreach ($g in @(Try-Get { Get-CimInstance Win32_VideoController })) {
    if (-not $g) { continue }
    $gpus += [ordered]@{
        name = "$($g.Name)".Trim(); driverVersion = "$($g.DriverVersion)"
        driverDate = if ($g.DriverDate) { $g.DriverDate.ToString('yyyy-MM-dd') } else { '' }
        status = "$($g.Status)"; errorCode = [int]$g.ConfigManagerErrorCode
    }
}
$r.gpus = $gpus
$vols = @()
foreach ($v in @(Try-Get { Get-Volume | Where-Object { $_.DriveLetter -and $_.DriveType -eq 'Fixed' } })) {
    if (-not $v) { continue }
    $vols += [ordered]@{
        letter = "$($v.DriveLetter):"; label = "$($v.FileSystemLabel)"; fileSystem = "$($v.FileSystem)"
        sizeGb = [math]::Round($v.Size / 1GB, 1); freeGb = [math]::Round($v.SizeRemaining / 1GB, 1); health = "$($v.HealthStatus)"
    }
}
$r.volumes = $vols
$r.systemDrive = "$env:SystemDrive"

'@@STEP|Batterie'
$bat = Try-Get { Get-CimInstance Win32_Battery | Select-Object -First 1 }
$r.batteryPresent = [bool]$bat
if ($bat) {
    $static = Try-Get { Get-CimInstance -Namespace 'root\wmi' -ClassName BatteryStaticData | Select-Object -First 1 }
    $full = Try-Get { Get-CimInstance -Namespace 'root\wmi' -ClassName BatteryFullChargedCapacity | Select-Object -First 1 }
    $cyc = Try-Get { Get-CimInstance -Namespace 'root\wmi' -ClassName BatteryCycleCount | Select-Object -First 1 }
    if ($static) { $r.batteryDesignMwh = [int64]$static.DesignedCapacity }
    if ($full) { $r.batteryFullMwh = [int64]$full.FullChargedCapacity }
    if ($cyc) { $r.batteryCycles = [int]$cyc.CycleCount }
    $r.batteryChargePercent = [int]$bat.EstimatedChargeRemaining
}

'@@STEP|Périphériques et journaux'
$bad = @()
foreach ($d in @(Try-Get { Get-CimInstance Win32_PnPEntity -Filter 'ConfigManagerErrorCode <> 0' })) {
    if (-not $d) { continue }
    # Code 22 = désactivé volontairement, 45 = périphérique débranché : pas des pannes.
    if ([int]$d.ConfigManagerErrorCode -in 22, 45) { continue }
    $bad += [ordered]@{ name = if ($d.Name) { "$($d.Name)" } else { "$($d.DeviceID)" }; code = [int]$d.ConfigManagerErrorCode }
}
$r.devicesInError = $bad
$r.crashes30d = Count-Events @{ LogName = 'System'; ProviderName = 'Microsoft-Windows-WER-SystemErrorReporting'; Id = 1001; StartTime = $since }
$r.unexpectedShutdowns30d = Count-Events @{ LogName = 'System'; ProviderName = 'Microsoft-Windows-Kernel-Power'; Id = 41; StartTime = $since }
$r.wheaErrors30d = Count-Events @{ LogName = 'System'; ProviderName = 'Microsoft-Windows-WHEA-Logger'; Level = 2, 3; StartTime = $since }
$r.diskErrors30d = Count-Events @{ LogName = 'System'; ProviderName = 'disk', 'Ntfs', 'stornvme', 'storahci'; Level = 1, 2, 3; StartTime = $since }
$r.appCrashes30d = Count-Events @{ LogName = 'Application'; ProviderName = 'Application Error'; Id = 1000; StartTime = $since }

'@@STEP|Démarrage et fichiers temporaires'
$startup = 0
foreach ($p in 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run', 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run') {
    $k = Try-Get { Get-Item -LiteralPath $p }
    if ($k) { $startup += @($k.GetValueNames() | Where-Object { $_ }).Count }
}
foreach ($f in [Environment]::GetFolderPath('Startup'), [Environment]::GetFolderPath('CommonStartup')) {
    if ($f -and (Test-Path -LiteralPath $f)) { $startup += @(Get-ChildItem -LiteralPath $f -File -Force | Where-Object { $_.Name -ne 'desktop.ini' }).Count }
}
$r.startupCount = $startup
$tempBytes = 0
foreach ($t in $env:TEMP, (Join-Path $env:windir 'Temp')) {
    $s = Try-Get { (Get-ChildItem -LiteralPath $t -Recurse -Force -File -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum }
    if ($s) { $tempBytes += $s }
}
$r.tempMb = [math]::Round($tempBytes / 1MB)

'@@STEP|Réseau'
$r.internet = $false
try {
    $tcp = New-Object System.Net.Sockets.TcpClient
    $ar = $tcp.BeginConnect('www.msftconnecttest.com', 443, $null, $null)
    if ($ar.AsyncWaitHandle.WaitOne(2500) -and $tcp.Connected) { $r.internet = $true }
    $tcp.Close()
} catch { }

'@@JSON|' + (ConvertTo-Json -InputObject $r -Compress -Depth 4)
