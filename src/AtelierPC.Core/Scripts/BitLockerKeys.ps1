# AtelierPC - Clés de récupération BitLocker (lecture seule).
# Sortie UNIQUEMENT sous forme « @@JSON|… » : l'application les affiche à l'écran
# et ne les écrit jamais dans le journal.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

try {
    $list = foreach ($v in @(Get-CimInstance -Namespace 'root\cimv2\Security\MicrosoftVolumeEncryption' -ClassName Win32_EncryptableVolume)) {
        $ids = (Invoke-CimMethod -InputObject $v -MethodName GetKeyProtectors -Arguments @{ KeyProtectorType = [uint32]3 }).VolumeKeyProtectorID
        foreach ($id in @($ids)) {
            if (-not $id) { continue }
            $pw = (Invoke-CimMethod -InputObject $v -MethodName GetKeyProtectorNumericalPassword -Arguments @{ VolumeKeyProtectorID = $id }).NumericalPassword
            [ordered]@{ mountPoint = "$($v.DriveLetter)"; keyProtectorId = "$id"; recoveryPassword = "$pw" }
        }
    }
    '@@JSON|' + (ConvertTo-Json -InputObject @($list) -Compress -Depth 3)
    '@@RESULT|OK|NOREBOOT|Lecture des protecteurs BitLocker terminée.'
} catch {
    '@@RESULT|FAIL|NOREBOOT|BitLocker indisponible sur ce poste ou lecture refusée.'
    exit 1
}
