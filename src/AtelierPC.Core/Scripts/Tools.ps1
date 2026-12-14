param([ValidateSet('Inventory','Remove','Brightness','ReadBrightness','Ocr','Services')][string]$Mode,
      [string]$Value)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=New-Object System.Text.UTF8Encoding($false)
function JsonLine($item){'@@JSON|'+(ConvertTo-Json -InputObject $item -Compress)}
function WaitWinRT($op,[Type]$type){
    $method=[System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
        $_.Name -eq 'AsTask' -and $_.IsGenericMethod -and $_.GetParameters().Length -eq 1 -and $_.GetGenericArguments().Length -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq ('IAsyncOperation'+[char]96+'1')
    } | Select-Object -First 1
    $task=$method.MakeGenericMethod($type).Invoke($null,@($op))
    return $task.GetAwaiter().GetResult()
}
try {
    switch($Mode){
        'Inventory' {
            Get-AppxPackage | Where-Object {!$_.NonRemovable -and !$_.IsFramework} | ForEach-Object {JsonLine @{Name=$_.Name;Version="$($_.Version)"}}
        }
        'Remove' {
            if($Value -notmatch '^[A-Za-z0-9.]+$'){throw 'Nom invalide.'}
            $apps=@(Get-AppxPackage -Name $Value | Where-Object {$_.Name -eq $Value -and !$_.NonRemovable -and !$_.IsFramework})
            if(!$apps.Count){throw 'Paquet absent ou protégé.'}
            foreach($app in $apps){Remove-AppxPackage -Package $app.PackageFullName -ErrorAction Stop}
            if(Get-AppxPackage -Name $Value){throw 'Le paquet est encore installé.'}
        }
        'Services' {
            Get-CimInstance Win32_Service | ForEach-Object {JsonLine @{Name=$_.Name;Display=$_.DisplayName;State=$_.State;Start=$_.StartMode}}
        }
        'ReadBrightness' {
            Get-CimInstance -Namespace root/WMI -ClassName WmiMonitorBrightness | Where-Object Active | ForEach-Object {JsonLine @{Level=[int]$_.CurrentBrightness;Name=$_.InstanceName}}
        }
        'Brightness' {
            if([int]$Value -lt 5 -or [int]$Value -gt 100){throw 'Luminosité hors limites.'}
            $targets=@(Get-CimInstance -Namespace root/WMI -ClassName WmiMonitorBrightnessMethods | Where-Object Active)
            if(!$targets.Count){throw 'Aucun écran interne compatible.'}
            foreach($target in $targets){
                $result=Invoke-CimMethod -InputObject $target -MethodName WmiSetBrightness -Arguments @{Timeout=[uint32]1;Brightness=[byte]$Value}
                if($result.ReturnValue -ne 0){throw 'Réglage refusé.'}
            }
        }
        'Ocr' {
            Add-Type -AssemblyName System.Runtime.WindowsRuntime
            $null=[Windows.Storage.StorageFile,Windows.Storage,ContentType=WindowsRuntime]
            $null=[Windows.Storage.Streams.IRandomAccessStreamWithContentType,Windows.Storage.Streams,ContentType=WindowsRuntime]
            $null=[Windows.Graphics.Imaging.BitmapDecoder,Windows.Graphics.Imaging,ContentType=WindowsRuntime]
            $null=[Windows.Graphics.Imaging.SoftwareBitmap,Windows.Graphics.Imaging,ContentType=WindowsRuntime]
            $null=[Windows.Media.Ocr.OcrEngine,Windows.Foundation,ContentType=WindowsRuntime]
            $null=[Windows.Media.Ocr.OcrResult,Windows.Foundation,ContentType=WindowsRuntime]
            $engine=[Windows.Media.Ocr.OcrEngine]::TryCreateFromUserProfileLanguages()
            if(!$engine){throw 'Aucune langue OCR Windows installée.'}
            $file=WaitWinRT ([Windows.Storage.StorageFile]::GetFileFromPathAsync($Value)) ([Windows.Storage.StorageFile])
            $stream=WaitWinRT ($file.OpenReadAsync()) ([Windows.Storage.Streams.IRandomAccessStreamWithContentType])
            $decoder=WaitWinRT ([Windows.Graphics.Imaging.BitmapDecoder]::CreateAsync($stream)) ([Windows.Graphics.Imaging.BitmapDecoder])
            $bitmap=WaitWinRT ($decoder.GetSoftwareBitmapAsync()) ([Windows.Graphics.Imaging.SoftwareBitmap])
            $result=WaitWinRT ($engine.RecognizeAsync($bitmap)) ([Windows.Media.Ocr.OcrResult])
            foreach($line in $result.Lines){JsonLine @{Text=$line.Text}}
            $bitmap.Dispose();$stream.Dispose()
        }
    }
    '@@RESULT|OK|NOREBOOT|Opération terminée.'
}catch{
    '@@RESULT|FAIL|NOREBOOT|'+($_.Exception.Message -replace '[\r\n|]+',' ')
    exit 1
}
