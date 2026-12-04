# AtelierPC - Erreurs système des 7 derniers jours, regroupées (lecture seule).
$ErrorActionPreference = 'SilentlyContinue'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

$events = @(Get-WinEvent -FilterHashtable @{ LogName = 'System'; Level = 1, 2; StartTime = (Get-Date).AddDays(-7) } -MaxEvents 1000)
if ($events.Count -eq 0) { '@@RESULT|OK|NOREBOOT|Aucune erreur système en 7 jours.'; exit 0 }

$groups = $events | Group-Object ProviderName, Id | Sort-Object Count -Descending | Select-Object -First 15
foreach ($g in $groups) {
    $e = $g.Group | Sort-Object TimeCreated -Descending | Select-Object -First 1
    $msg = "$($e.Message)" -replace '\s+', ' '
    if ($msg.Length -gt 160) { $msg = $msg.Substring(0, 160) + '…' }
    $lvl = if ($e.Level -eq 1) { 'CRITIQUE' } else { 'Erreur' }
    "  $($g.Count) x  [$lvl] $($e.ProviderName) (ID $($e.Id)) - dernière : $($e.TimeCreated.ToString('dd/MM HH:mm'))"
    "       $msg"
}
$crit = @($events | Where-Object { $_.Level -eq 1 }).Count
if ($crit -gt 0) { "@@RESULT|WARN|NOREBOOT|$($events.Count) erreur(s) dont $crit critique(s) en 7 jours." }
else { "@@RESULT|OK|NOREBOOT|$($events.Count) erreur(s) en 7 jours, aucune critique." }
