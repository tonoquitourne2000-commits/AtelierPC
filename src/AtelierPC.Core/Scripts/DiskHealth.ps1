# AtelierPC - Santé des disques (lecture seule : aucun CHKDSK, aucun test de surface).
$ErrorActionPreference = 'SilentlyContinue'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

$problems = 0
$disks = @(Get-PhysicalDisk | Sort-Object DeviceId)
if ($disks.Count -eq 0) { '@@RESULT|WARN|NOREBOOT|Aucun disque physique détecté.'; exit 0 }

foreach ($d in $disks) {
    $size = [math]::Round($d.Size / 1GB)
    "=== Disque $($d.DeviceId) : $("$($d.FriendlyName)".Trim()) - $($d.MediaType) $($d.BusType) - $size Go"
    "    État : $($d.HealthStatus) / $($d.OperationalStatus)"
    if ("$($d.HealthStatus)" -ne 'Healthy') { "@@WARN|Disque $($d.DeviceId) ($("$($d.FriendlyName)".Trim())) : état $($d.HealthStatus)."; $problems++ }
    try {
        $c = Get-StorageReliabilityCounter -PhysicalDisk $d -ErrorAction Stop
        if ($c.Temperature)   { "    Température : $($c.Temperature) °C (max $($c.TemperatureMax) °C)" }
        if ($c.Wear -ne $null) { "    Usure : $($c.Wear) %" }
        if ($c.PowerOnHours)  { "    Heures de fonctionnement : $($c.PowerOnHours)" }
        "    Erreurs de lecture : $([int]$c.ReadErrorsTotal) (non corrigées : $([int]$c.ReadErrorsUncorrected))"
        "    Erreurs d'écriture : $([int]$c.WriteErrorsTotal) (non corrigées : $([int]$c.WriteErrorsUncorrected))"
        if ($c.Wear -ge 80) { "@@WARN|Disque $($d.DeviceId) : usure élevée ($($c.Wear) %)."; $problems++ }
        if ([int]$c.ReadErrorsUncorrected -gt 0 -or [int]$c.WriteErrorsUncorrected -gt 0) { "@@WARN|Disque $($d.DeviceId) : erreurs non corrigées détectées."; $problems++ }
        if ($c.Temperature -ge 70) { "@@WARN|Disque $($d.DeviceId) : température élevée ($($c.Temperature) °C)."; $problems++ }
    } catch {
        '    Compteurs de fiabilité indisponibles (fréquent sur les disques USB).'
    }
}

if ($problems -gt 0) { "@@RESULT|WARN|NOREBOOT|$problems point(s) d'attention sur les disques. Disque instable : cloner avant toute intervention." }
else { "@@RESULT|OK|NOREBOOT|$($disks.Count) disque(s) analysé(s) : aucun problème signalé." }
