# AtelierPC - Installation de la clé Office et activation.
# La clé arrive sur l'ENTRÉE STANDARD : elle n'apparaît ni dans la ligne de commande,
# ni dans un fichier, ni dans la sortie. Elle passe par l'API de licence de Windows
# (SoftwareLicensingService), comme ospp.vbs, sans argument visible.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

$key = $null
try {
    $key = [Console]::In.ReadLine()
    if (-not $key) { throw 'Aucune clé reçue.' }
    $key = $key.Trim()

    '@@STEP|Installation de la clé (API de licence Windows)'
    $svc = Get-CimInstance -ClassName SoftwareLicensingService
    [void](Invoke-CimMethod -InputObject $svc -MethodName InstallProductKey -Arguments @{ ProductKey = $key })
    $key = $null
    [void](Invoke-CimMethod -InputObject $svc -MethodName RefreshLicenseStatus)

    $filter = "ApplicationId='0ff1ce15-a989-479d-af46-f275c6370663' AND PartialProductKey IS NOT NULL"
    $lics = @(Get-CimInstance -ClassName SoftwareLicensingProduct -Filter $filter)
    if ($lics.Count -eq 0) {
        '@@RESULT|FAIL|NOREBOOT|Aucune licence Office détectée après la saisie de la clé. Office est-il installé, et la clé correspond-elle à cette édition ?'
        exit 1
    }

    '@@STEP|Activation en ligne'
    foreach ($l in $lics) {
        "Activation : $($l.Name)"
        try { [void](Invoke-CimMethod -InputObject $l -MethodName Activate) }
        catch { "@@WARN|Activation de $($l.Name) : $($_.Exception.Message)" }
    }
    [void](Invoke-CimMethod -InputObject $svc -MethodName RefreshLicenseStatus)

    $labels = @{ 0 = 'Non licencié'; 1 = 'Activé'; 2 = 'Période de grâce'; 3 = 'Période de grâce (OOT)'; 4 = 'Non authentique'; 5 = 'Notification'; 6 = 'Grâce étendue' }
    $activated = $false
    foreach ($l in @(Get-CimInstance -ClassName SoftwareLicensingProduct -Filter $filter)) {
        $st = [int]$l.LicenseStatus
        $txt = $labels[$st]
        if (-not $txt) { $txt = "État $st" }
        if ($st -eq 1) { $activated = $true; "  $($l.Name) : $txt" } else { "@@WARN|$($l.Name) : $txt" }
    }

    if ($activated) { '@@RESULT|OK|NOREBOOT|Office est activé.' ; exit 0 }
    '@@RESULT|FAIL|NOREBOOT|Office n''est pas activé. Codes fréquents : 0xC004F050 clé invalide pour cette édition, 0xC004C008 limite d''activations atteinte, 0xC004F074 serveur KMS injoignable.'
    exit 1
} catch {
    $msg = $_.Exception.Message
    if ($key) { $msg = $msg.Replace($key, '*****').Replace($key.Replace('-', ''), '*****') }
    "@@RESULT|FAIL|NOREBOOT|Licence Office : $msg"
    exit 1
} finally {
    $key = $null
}
