# AtelierPC - Fiche du poste (lecture seule).
# Sortie : une ligne « @@JSON|{...} ». Chaque information est facultative :
# une erreur sur l'une n'empêche pas les autres.
$ErrorActionPreference = 'SilentlyContinue'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

function Try-Get([scriptblock]$Block) { try { & $Block } catch { $null } }

$r = [ordered]@{}

$cs   = Try-Get { Get-CimInstance Win32_ComputerSystem }
$os   = Try-Get { Get-CimInstance Win32_OperatingSystem }
$bios = Try-Get { Get-CimInstance Win32_BIOS }
$cpu  = Try-Get { Get-CimInstance Win32_Processor | Select-Object -First 1 }

$r.computerName = $env:COMPUTERNAME
if ($cs)   { $r.manufacturer = $cs.Manufacturer; $r.model = $cs.Model; $r.ramGb = [math]::Round($cs.TotalPhysicalMemory / 1GB, 1) }
if ($bios) { $r.serialNumber = "$($bios.SerialNumber)".Trim() }
if ($os) {
    $r.osCaption = $os.Caption
    $r.osBuild = "$($os.BuildNumber)"
    $r.isWindows11 = ([int]$os.BuildNumber -ge 22000)
    $r.lastBoot = $os.LastBootUpTime.ToString('s')
}
$cv = Try-Get { Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' }
if ($cv) {
    if ($cv.DisplayVersion) { $r.osDisplayVersion = $cv.DisplayVersion } elseif ($cv.ReleaseId) { $r.osDisplayVersion = $cv.ReleaseId }
    if ($cv.UBR -ne $null -and $r.osBuild) { $r.osBuild = "$($r.osBuild).$($cv.UBR)" }
}
if ($cpu) { $r.cpuName = "$($cpu.Name)".Trim(); $r.cpuCores = [int]$cpu.NumberOfCores; $r.cpuThreads = [int]$cpu.NumberOfLogicalProcessors }

# Activation de Windows
$lic = Try-Get { Get-CimInstance SoftwareLicensingProduct -Filter "ApplicationId='55c92734-d682-4d71-983e-d6ec3f16059f' AND PartialProductKey IS NOT NULL" }
if ($lic) { $r.osActivated = [bool](@($lic) | Where-Object { $_.LicenseStatus -eq 1 }) }

# Dernière mise à jour installée
$hf = Try-Get { Get-HotFix | Where-Object { $_.InstalledOn } | Sort-Object InstalledOn -Descending | Select-Object -First 1 }
if ($hf) { $r.lastUpdate = ([datetime]$hf.InstalledOn).ToString('yyyy-MM-dd') }

# Lecteur et disque système
$sysLetter = $env:SystemDrive.TrimEnd(':')
$vol = Try-Get { Get-Volume -DriveLetter $sysLetter }
if ($vol) { $r.systemDriveSizeGb = [math]::Round($vol.Size / 1GB, 1); $r.systemDriveFreeGb = [math]::Round($vol.SizeRemaining / 1GB, 1) }
$part = Try-Get { Get-Partition -DriveLetter $sysLetter }
if ($part) {
    $pd = Try-Get { Get-PhysicalDisk | Where-Object { $_.DeviceId -eq "$($part.DiskNumber)" } | Select-Object -First 1 }
    if ($pd) { $r.systemDiskModel = "$($pd.FriendlyName)".Trim(); $r.systemDiskMedia = "$($pd.MediaType)"; $r.systemDiskHealth = "$($pd.HealthStatus)" }
}

# BitLocker du lecteur système
$enc = Try-Get { Get-CimInstance -Namespace 'root\cimv2\Security\MicrosoftVolumeEncryption' -ClassName Win32_EncryptableVolume -Filter "DriveLetter='$($env:SystemDrive)'" }
if ($enc) { $r.bitLockerProtection = [int]$enc.ProtectionStatus }

# Microsoft Defender (absent si un autre antivirus le remplace)
$mp = Try-Get { Get-MpComputerStatus }
if ($mp) { $r.defenderRealtime = [bool]$mp.RealTimeProtectionEnabled; $r.defenderSignatureDate = $mp.AntivirusSignatureLastUpdated.ToString('s') }

# Réseau
$cfg = Try-Get { Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway -and $_.NetAdapter.Status -eq 'Up' } | Select-Object -First 1 }
if ($cfg) {
    $r.networkAdapter = $cfg.InterfaceAlias
    $r.ipAddress = ($cfg.IPv4Address | Select-Object -First 1).IPAddress
    $r.gateway = ($cfg.IPv4DefaultGateway | Select-Object -First 1).NextHop
}
$r.internetReachable = $false
try {
    $tcp = New-Object System.Net.Sockets.TcpClient
    $ar = $tcp.BeginConnect('www.msftconnecttest.com', 443, $null, $null)
    if ($ar.AsyncWaitHandle.WaitOne(2500) -and $tcp.Connected) { $r.internetReachable = $true }
    $tcp.Close()
} catch { }

# Comptes : celui qui exécute AtelierPC et celui de la session ouverte
$r.currentUser = [Security.Principal.WindowsIdentity]::GetCurrent().Name
$ex = Try-Get { Get-CimInstance Win32_Process -Filter "Name='explorer.exe'" | Select-Object -First 1 }
if ($ex) {
    $owner = Try-Get { Invoke-CimMethod -InputObject $ex -MethodName GetOwner }
    if ($owner -and $owner.User) { $r.explorerUser = if ($owner.Domain) { "$($owner.Domain)\$($owner.User)" } else { $owner.User } }
}

'@@JSON|' + ($r | ConvertTo-Json -Compress -Depth 3)
