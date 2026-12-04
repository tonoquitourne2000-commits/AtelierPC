# AtelierPC - Rapport de diagnostic complet (lecture seule, aucun CHKDSK, aucune réparation).
param([Parameter(Mandatory = $true)][string]$OutDir)
$ErrorActionPreference = 'SilentlyContinue'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
New-Item -ItemType Directory -Path $OutDir -Force | Out-Null

$utf8 = New-Object System.Text.UTF8Encoding($true)
function Save([string]$Name, $Content) {
    $text = ($Content | Out-String -Width 220)
    [System.IO.File]::WriteAllText((Join-Path $OutDir $Name), $text, $utf8)
}
function Native([string]$Exe, [string[]]$ArgList) {
    try { & $Exe @ArgList 2>&1 | ForEach-Object { "$_" } } catch { "Erreur : $($_.Exception.Message)" }
}

$findings = New-Object System.Collections.Generic.List[string]
$steps = 10
$i = 0
function Step([string]$t) { $script:i++; "@@PROGRESS|$([math]::Round(100 * ($script:i - 1) / $script:steps))|$t"; "@@STEP|$t" }

Step 'Informations système'
Save '01_systeme.txt' (Native "$env:SystemRoot\System32\systeminfo.exe" @())

Step 'Processeur et mémoire'
Save '02_processeur_memoire.txt' @(
    Get-CimInstance Win32_Processor | Format-List Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed
    Get-CimInstance Win32_PhysicalMemory | Format-Table BankLabel, Capacity, Speed, Manufacturer, PartNumber -AutoSize
)

Step 'Disques, partitions et volumes'
$disks = @(Get-PhysicalDisk)
Save '03_disques.txt' @(
    Get-Disk | Format-Table Number, FriendlyName, BusType, PartitionStyle, Size, HealthStatus, OperationalStatus, IsOffline, IsReadOnly -AutoSize
    Get-Partition | Format-Table DiskNumber, PartitionNumber, DriveLetter, Size, Type -AutoSize
    Get-Volume | Format-Table DriveLetter, FileSystemLabel, FileSystem, HealthStatus, Size, SizeRemaining -AutoSize
)
foreach ($d in $disks) {
    if ("$($d.HealthStatus)" -ne 'Healthy') { $findings.Add("Disque « $($d.FriendlyName) » : état $($d.HealthStatus).") }
}
foreach ($v in @(Get-Volume | Where-Object { $_.DriveLetter -and $_.Size -gt 0 })) {
    $pct = [math]::Round(100 * $v.SizeRemaining / $v.Size)
    if ($pct -lt 10) { $findings.Add("Lecteur $($v.DriveLetter): presque plein ($pct % libre).") }
}

Step 'Fiabilité des disques'
Save '04_fiabilite_disques.txt' @(foreach ($d in $disks) {
    "=== $($d.FriendlyName) ($($d.MediaType), $($d.BusType)) - $($d.HealthStatus)"
    try { Get-StorageReliabilityCounter -PhysicalDisk $d -ErrorAction Stop | Format-List Temperature, TemperatureMax, Wear, PowerOnHours, ReadErrorsTotal, ReadErrorsUncorrected, WriteErrorsTotal, WriteErrorsUncorrected }
    catch { 'Compteurs de fiabilité indisponibles pour ce disque.' }
})

Step 'Périphériques en erreur et pilotes'
$bad = @(Get-CimInstance Win32_PnPEntity -Filter 'ConfigManagerErrorCode <> 0')
Save '05_peripheriques_en_erreur.txt' ($(if ($bad.Count) { $bad | Format-Table Name, PNPClass, ConfigManagerErrorCode, DeviceID -AutoSize } else { 'Aucun périphérique en erreur.' }))
if ($bad.Count) { $findings.Add("$($bad.Count) périphérique(s) en erreur (voir 05_peripheriques_en_erreur.txt).") }
Save '06_pilotes.txt' (Native "$env:SystemRoot\System32\driverquery.exe" @('/v', '/fo', 'list'))

Step 'Services essentiels'
Save '07_services.txt' (Get-Service wuauserv, BITS, CryptSvc, WinDefend, Spooler, Dnscache, Dhcp, EventLog, mpssvc | Format-Table Name, DisplayName, Status, StartType -AutoSize)

Step 'Réseau'
$gw = (Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway -and $_.NetAdapter.Status -eq 'Up' } | Select-Object -First 1).IPv4DefaultGateway.NextHop
Save '08_reseau.txt' @(
    Native "$env:SystemRoot\System32\ipconfig.exe" @('/all')
    Native "$env:SystemRoot\System32\route.exe" @('print')
    "=== Passerelle : $gw"
    $(if ($gw) { Test-Connection -ComputerName $gw -Count 2 -ErrorAction SilentlyContinue | Format-Table Address, ResponseTime -AutoSize })
)
if (-not $gw) { $findings.Add('Aucune passerelle réseau active.') }

Step 'Périphériques USB et alimentation'
Save '09_usb_alimentation.txt' @(
    Get-PnpDevice -PresentOnly -Class USB | Format-Table Status, FriendlyName -AutoSize
    Native "$env:SystemRoot\System32\powercfg.exe" @('/getactivescheme')
    Native "$env:SystemRoot\System32\powercfg.exe" @('/a')
)

Step 'Erreurs système des 7 derniers jours'
$events = @(Get-WinEvent -FilterHashtable @{ LogName = 'System'; Level = 1, 2; StartTime = (Get-Date).AddDays(-7) } -MaxEvents 300)
Save '10_erreurs_systeme_7j.txt' ($events | Select-Object TimeCreated, Id, ProviderName, LevelDisplayName, Message | Format-List)
$crit = @($events | Where-Object { $_.Level -eq 1 })
if ($crit.Count) { $findings.Add("$($crit.Count) évènement(s) critique(s) en 7 jours (ex. arrêts brutaux).") }

Step 'Logiciels installés'
$apps = foreach ($k in 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*') {
    Get-ItemProperty $k | Where-Object { $_.DisplayName -and -not $_.SystemComponent } | Select-Object DisplayName, DisplayVersion, Publisher
}
Save '11_logiciels_installes.txt' ($apps | Sort-Object DisplayName -Unique | Format-Table -AutoSize)

$summary = @(
    "AtelierPC - Rapport de diagnostic"
    "Poste : $env:COMPUTERNAME"
    "Date  : $(Get-Date -Format 'dd/MM/yyyy HH:mm')"
    ''
    'Points à vérifier :'
    $(if ($findings.Count) { $findings | ForEach-Object { " - $_" } } else { ' - Aucun problème évident détecté.' })
    ''
    'Aucun CHKDSK, aucune réparation ni écriture sur les disques n''a été effectuée.'
)
Save '00_RESUME.txt' $summary
'@@PROGRESS|100|Rapport terminé'
foreach ($f in $findings) { "@@WARN|$f" }
if ($findings.Count) { "@@RESULT|WARN|NOREBOOT|Rapport créé : $($findings.Count) point(s) à vérifier (voir 00_RESUME.txt)." }
else { '@@RESULT|OK|NOREBOOT|Rapport créé : aucun problème évident.' }
