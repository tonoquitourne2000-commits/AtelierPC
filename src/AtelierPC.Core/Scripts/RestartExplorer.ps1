# AtelierPC - Redémarrage de l'Explorateur Windows.
# Windows relance automatiquement l'Explorateur dans la session de l'utilisateur ;
# on ne le lance nous-mêmes qu'en dernier recours.
$ErrorActionPreference = 'SilentlyContinue'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

Get-Process -Name explorer | Stop-Process -Force
for ($i = 0; $i -lt 16; $i++) {
    Start-Sleep -Milliseconds 500
    if (Get-Process -Name explorer) { '@@RESULT|OK|NOREBOOT|Explorateur redémarré.'; exit 0 }
}
Start-Process -FilePath "$env:SystemRoot\explorer.exe"
'@@RESULT|WARN|NOREBOOT|Explorateur relancé manuellement. Si la barre des tâches ne revient pas, fermez puis rouvrez la session.'
