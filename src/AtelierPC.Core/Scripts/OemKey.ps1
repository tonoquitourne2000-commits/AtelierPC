# AtelierPC - Clé de produit Windows inscrite dans le BIOS/UEFI par le fabricant (lecture seule).
# La clé ne sort que sur une ligne « @@JSON| », jamais écrite dans le journal.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
try {
    $s = Get-CimInstance SoftwareLicensingService
    $key = "$($s.OA3xOriginalProductKey)".Trim()
    $desc = "$($s.OA3xOriginalProductKeyDescription)".Trim()
    '@@JSON|' + (ConvertTo-Json -InputObject ([ordered]@{ key = $key; description = $desc }) -Compress)
    if ($key) { '@@RESULT|OK|NOREBOOT|Clé du fabricant trouvée dans le BIOS.' }
    else { '@@RESULT|WARN|NOREBOOT|Aucune clé Windows dans le BIOS (poste sans licence OEM intégrée, ou licence numérique liée au matériel).' }
} catch {
    '@@RESULT|FAIL|NOREBOOT|Lecture impossible : ' + $_.Exception.Message
    exit 1
}
