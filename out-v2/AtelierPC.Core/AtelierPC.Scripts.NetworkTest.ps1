# AtelierPC - Test réseau et Internet (lecture seule). La passerelle est détectée, pas supposée.
$ErrorActionPreference = 'SilentlyContinue'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

function Ping-Host([string]$Target) {
    $p = New-Object System.Net.NetworkInformation.Ping
    try { $r = $p.Send($Target, 1500); return ($r.Status -eq 'Success') } catch { return $false } finally { $p.Dispose() }
}
function Test-Tcp([string]$HostName, [int]$Port) {
    try {
        $t = New-Object System.Net.Sockets.TcpClient
        $ar = $t.BeginConnect($HostName, $Port, $null, $null)
        $ok = $ar.AsyncWaitHandle.WaitOne(3000) -and $t.Connected
        $t.Close(); return $ok
    } catch { return $false }
}

$issues = New-Object System.Collections.Generic.List[string]

'@@STEP|Cartes réseau'
foreach ($a in @(Get-NetAdapter | Sort-Object Status, Name)) { "  $($a.Name) - $($a.InterfaceDescription) - $($a.Status) - $($a.LinkSpeed)" }

$cfg = Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway -and $_.NetAdapter.Status -eq 'Up' } | Select-Object -First 1
if (-not $cfg) {
    '@@RESULT|FAIL|NOREBOOT|Aucune connexion réseau active avec passerelle (câble, Wi-Fi ou DHCP à vérifier).'
    exit 0
}
$ip = ($cfg.IPv4Address | Select-Object -First 1).IPAddress
$gw = ($cfg.IPv4DefaultGateway | Select-Object -First 1).NextHop
$dns = ($cfg.DNSServer | Where-Object { $_.AddressFamily -eq 2 } | ForEach-Object { $_.ServerAddresses }) -join ', '
"  Connexion active : $($cfg.InterfaceAlias) - IP $ip - passerelle $gw - DNS $dns"
if ($ip -like '169.254.*') { $issues.Add('Adresse IP automatique 169.254.x.x : le DHCP ne répond pas.') }

'@@STEP|Passerelle'
if (Ping-Host $gw) { "  OK : la passerelle $gw répond." } else { $issues.Add("La passerelle $gw ne répond pas au ping (certaines box le bloquent).") }

'@@STEP|Internet (adresse IP)'
$ipOk = (Ping-Host '1.1.1.1') -or (Ping-Host '8.8.8.8')
if ($ipOk) { '  OK : Internet joignable par adresse IP.' } else { $issues.Add('Internet ne répond pas par adresse IP (1.1.1.1 / 8.8.8.8).') }

'@@STEP|Résolution DNS'
$dnsOk = $false
try { $res = [System.Net.Dns]::GetHostAddresses('www.microsoft.com'); $dnsOk = $res.Count -gt 0 } catch { }
if ($dnsOk) { '  OK : la résolution DNS fonctionne.' } else { $issues.Add('La résolution DNS échoue (serveur DNS à vérifier).') }

'@@STEP|Accès HTTPS'
if (Test-Tcp 'www.microsoft.com' 443) { '  OK : connexion HTTPS vers microsoft.com.' } else { $issues.Add('Connexion HTTPS impossible (pare-feu, proxy ou filtrage).') }

foreach ($m in $issues) { "@@WARN|$m" }
if ($issues.Count -eq 0) { '@@RESULT|OK|NOREBOOT|Réseau et Internet fonctionnent.' }
elseif ($ipOk -and $dnsOk) { "@@RESULT|WARN|NOREBOOT|Internet fonctionne, avec $($issues.Count) point(s) à vérifier." }
else { "@@RESULT|FAIL|NOREBOOT|Problème de connexion : $($issues[0])" }
