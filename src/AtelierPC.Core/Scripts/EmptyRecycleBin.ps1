# AtelierPC - Vidage de la corbeille de tous les lecteurs.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
try {
    Clear-RecycleBin -Force -ErrorAction Stop
    '@@RESULT|OK|NOREBOOT|Corbeille vidée.'
} catch {
    # Une corbeille déjà vide provoque aussi une erreur : on distingue ce cas.
    $err = $_.Exception.Message
    $empty = $true
    try { $empty = ((New-Object -ComObject Shell.Application).NameSpace(10).Items().Count -eq 0) } catch { }
    if ($empty) { '@@RESULT|OK|NOREBOOT|Corbeille déjà vide.' }
    else { "@@RESULT|WARN|NOREBOOT|Corbeille : vidage incomplet ($err)." }
}
