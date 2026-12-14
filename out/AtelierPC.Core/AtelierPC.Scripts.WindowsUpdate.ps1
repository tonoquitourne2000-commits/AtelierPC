# AtelierPC - Windows Update via l'API native de l'Agent Windows Update
# (mises à jour logicielles ET pilotes). Repris et enrichi du kit USB FH.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

$reboot = $false
$failed = 0
$warned = 0
try {
    '@@STEP|Windows Update : recherche des mises à jour (plusieurs minutes possibles)'
    '@@PROGRESS|2|Recherche des mises à jour'
    $session  = New-Object -ComObject Microsoft.Update.Session
    $session.ClientApplicationID = 'AtelierPC'
    $searcher = $session.CreateUpdateSearcher()
    $found    = $searcher.Search('IsInstalled=0 and IsHidden=0')
    $count    = $found.Updates.Count
    "Windows Update : $count mise(s) à jour disponible(s)."

    if ($count -eq 0) {
        '@@RESULT|OK|NOREBOOT|Windows est déjà à jour.'
        exit 0
    }

    $toInstall = New-Object -ComObject Microsoft.Update.UpdateColl
    foreach ($u in $found.Updates) {
        if ($u.InstallationBehavior.CanRequestUserInput) {
            "@@WARN|Ignorée (demande une interaction) : $($u.Title)"
            $warned++
            continue
        }
        if (-not $u.EulaAccepted) { $u.AcceptEula() }
        [void]$toInstall.Add($u)
        "  + $($u.Title)"
    }
    if ($toInstall.Count -eq 0) {
        '@@RESULT|WARN|NOREBOOT|Les mises à jour disponibles demandent une interaction : lancez-les depuis Paramètres > Windows Update.'
        exit 0
    }

    # Téléchargement, mise à jour par mise à jour pour suivre la progression.
    $n = $toInstall.Count
    for ($i = 0; $i -lt $n; $i++) {
        $u = $toInstall.Item($i)
        $pct = [math]::Round(5 + 45 * $i / $n)
        "@@PROGRESS|$pct|Téléchargement $($i + 1)/$n"
        if (-not $u.IsDownloaded) {
            $one = New-Object -ComObject Microsoft.Update.UpdateColl
            [void]$one.Add($u)
            $dl = $session.CreateUpdateDownloader()
            $dl.Updates = $one
            try { [void]$dl.Download() } catch { "@@WARN|Téléchargement impossible : $($u.Title) ($($_.Exception.Message))"; $warned++ }
        }
    }

    $ready = New-Object -ComObject Microsoft.Update.UpdateColl
    foreach ($u in $toInstall) { if ($u.IsDownloaded) { [void]$ready.Add($u) } }
    if ($ready.Count -eq 0) {
        '@@RESULT|FAIL|NOREBOOT|Aucune mise à jour n''a pu être téléchargée. Vérifiez la connexion Internet.'
        exit 1
    }

    $m = $ready.Count
    for ($i = 0; $i -lt $m; $i++) {
        $u = $ready.Item($i)
        $pct = [math]::Round(50 + 49 * $i / $m)
        "@@PROGRESS|$pct|Installation $($i + 1)/$m"
        $one = New-Object -ComObject Microsoft.Update.UpdateColl
        [void]$one.Add($u)
        $inst = $session.CreateUpdateInstaller()
        $inst.Updates = $one
        try {
            $res = $inst.Install()
            $code = $res.GetUpdateResult(0).ResultCode
            if ($res.RebootRequired) { $reboot = $true }
            switch ($code) {
                2 { "  OK : $($u.Title)" }
                3 { "@@WARN|Installée avec avertissements : $($u.Title)"; $warned++ }
                default { '@@ERROR|Échec (code {0}, 0x{1:X8}) : {2}' -f $code, $res.GetUpdateResult(0).HResult, $u.Title; $failed++ }
            }
        } catch {
            "@@ERROR|Échec : $($u.Title) ($($_.Exception.Message))"
            $failed++
        }
    }

    $rb = if ($reboot) { 'REBOOT' } else { 'NOREBOOT' }
    $ok = $m - $failed
    if ($failed -gt 0) { "@@RESULT|WARN|$rb|$ok mise(s) à jour installée(s), $failed en échec." }
    elseif ($warned -gt 0) { "@@RESULT|WARN|$rb|$ok mise(s) à jour installée(s), avec avertissements." }
    else { "@@RESULT|OK|$rb|$ok mise(s) à jour installée(s)." }
    exit 0
} catch {
    $msg = $_.Exception.Message
    "@@RESULT|FAIL|NOREBOOT|Windows Update : $msg"
    exit 1
}
