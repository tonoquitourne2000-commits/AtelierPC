param(
 [Parameter(Mandatory=$true)][ValidateSet('Block','Allow','Rules','Dns','Auto','Restore','Pause','Resume','Privacy','UndoPrivacy')][string]$Operation,
 [string]$Program, [string]$Medium, [string]$InterfaceId, [string]$Family, [string]$Servers, [int]$Days
)
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
$ErrorActionPreference='Stop'
$root='HKLM:\SOFTWARE\AtelierPC\Atelier'
function Done([string]$message){ Write-Output "@@RESULT|OK|NOREBOOT|$message" }
function ReadValue($path,$name){
    if(Test-Path -LiteralPath $path){return (Get-Item -LiteralPath $path).GetValue($name,$null)}
}
function SetValue($path,$name,$value,$type){
    if(!(Test-Path -LiteralPath $path)){New-Item -Path $path -Force | Out-Null}
    New-ItemProperty -LiteralPath $path -Name $name -Value $value -PropertyType $type -Force | Out-Null
    if((ReadValue $path $name) -ne $value){throw "Relecture impossible ($name)."}
}
function Snapshot($key,$data){
    $json=ConvertTo-Json -InputObject $data -Depth 6 -Compress
    SetValue $root $key $json String
}
function Firewall {
    $group='AtelierPC - Sorties'
    if($Operation -eq 'Rules'){
        Get-NetFirewallRule -PolicyStore PersistentStore | Where-Object { $_.Group -eq $group -and $_.Name -like 'AtelierPC-Out-*' } | ForEach-Object {
            $filter=$_ | Get-NetFirewallApplicationFilter
            '@@JSON|'+([ordered]@{Program=$filter.Program;Medium=$_.Description} | ConvertTo-Json -Compress)
        }
        Done 'Liste actualisée.'
        return
    }
    if($Medium -notin 'Any','Wired','Wireless'){throw 'Support réseau invalide.'}
    $sha=[Security.Cryptography.SHA256]::Create()
    $hash=$sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($Program.ToUpperInvariant()+'|'+$Medium))
    $id='AtelierPC-Out-'+[BitConverter]::ToString($hash).Replace('-','')
    $rule=Get-NetFirewallRule -PolicyStore PersistentStore -Name $id -ErrorAction SilentlyContinue
    if($rule -and ($rule.Group -ne $group -or ($rule | Get-NetFirewallApplicationFilter).Program -ne $Program)){throw 'Règle existante non reconnue.'}
    if($Operation -eq 'Allow'){
        if(!$rule){throw 'Aucune règle AtelierPC correspondante.'}
        $rule | Remove-NetFirewallRule
        if(Get-NetFirewallRule -Name $id -PolicyStore PersistentStore -ErrorAction SilentlyContinue){throw 'Règle encore présente.'}
        Done 'Règle AtelierPC retirée. Les autres règles restent en vigueur.'
        return
    }
    if(!(Test-Path -LiteralPath $Program -PathType Leaf)){throw 'Exécutable introuvable.'}
    if(!$rule){
        New-NetFirewallRule -Name $id -DisplayName ("AtelierPC · "+[IO.Path]::GetFileName($Program)+" · "+$Medium) -Group $group -Description $Medium -PolicyStore PersistentStore -Direction Outbound -Program $Program -Action Block -InterfaceType $Medium -Profile Any -Enabled True | Out-Null
    }
    $active=Get-NetFirewallRule -Name $id -PolicyStore ActiveStore -ErrorAction SilentlyContinue
    if(!$active -or $active.Enabled -ne 'True' -or $active.Action -ne 'Block' -or (Get-NetFirewallProfile | Where-Object {$_.Enabled -ne 'True'})){
        '@@RESULT|WARN|NOREBOOT|Règle enregistrée. Vérifiez les profils actifs et les stratégies du pare-feu.'
        return
    }
    Done "Règle de blocage sortant enregistrée pour $Program ($Medium)."
}
function ApplyDns($values){
    $exe=Join-Path ([Environment]::SystemDirectory) 'netsh.exe'
    $args1=@('interface',$Family,'set','dnsservers',"name=$index")
    if(!$values.Count){$args1+='source=dhcp'}
    else{$args1+=@('source=static',("address="+$values[0]),'validate=no')}
    & $exe @args1 | Out-Null
    if($LASTEXITCODE -ne 0){throw 'Modification DNS refusée.'}
    for($i=1;$i -lt $values.Count;$i++){
        & $exe interface $Family add dnsservers "name=$index" ("address="+$values[$i]) ("index="+($i+1)) validate=no | Out-Null
        if($LASTEXITCODE -ne 0){throw 'Ajout DNS refusé.'}
    }
    $actual=@((Get-DnsClientServerAddress -InterfaceIndex $index -AddressFamily $Family).ServerAddresses | ForEach-Object {([ipaddress]$_).ToString()})
    if($values.Count -gt 0 -and ($actual -join ',') -ne ($values -join ',')){throw 'Le DNS effectif diffère du DNS demandé.'}
    if(!$values.Count -and (ReadValue $path 'NameServer')){throw 'Réglage statique encore présent.'}
}
function Dns {
    $guid=([guid]$InterfaceId).ToString('B')
    $nic=[Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() | Where-Object {$_.Id -eq $guid}
    if(!$nic){throw 'Interface déconnectée ou absente.'}
    if($Family -eq 'IPv4'){$proto='Tcpip';$index=$nic.GetIPProperties().GetIPv4Properties().Index}
    elseif($Family -eq 'IPv6'){$proto='Tcpip6';$index=$nic.GetIPProperties().GetIPv6Properties().Index}
    else{throw 'Famille DNS invalide.'}
    $key="DNS-$guid-$Family"
    $path="HKLM:\SYSTEM\CurrentControlSet\Services\$proto\Parameters\Interfaces\$guid"
    if(!(Test-Path -LiteralPath $path)){throw 'Configuration IP de la carte introuvable.'}
    $before=@((ReadValue $path 'NameServer') -split '[,; ]+' | Where-Object {$_} | ForEach-Object {([ipaddress]$_).ToString()})
    $saved=ReadValue $root $key
    if($Operation -eq 'Restore'){
        if(!$saved){throw 'Aucune sauvegarde pour cette interface et cette famille IP.'}
        $target=@((ConvertFrom-Json -InputObject $saved).Addresses | Where-Object {$_} | ForEach-Object {([ipaddress]$_).ToString()})
    }else{
        $target=@($Servers -split ',' | Where-Object {$_} | ForEach-Object {([ipaddress]$_).ToString()})
        if(!$saved){Snapshot $key @{Addresses=$before}}
    }
    try{ApplyDns $target}
    catch{
        $why=$_.Exception.Message
        try{ApplyDns $before}catch{throw "$why Rétablissement automatique impossible. Vérifiez la carte."}
        throw "$why Réglages précédents rétablis."
    }
    if($Operation -eq 'Restore'){Remove-ItemProperty -LiteralPath $root -Name $key}
    $label=if($target.Count){$target -join ', '}else{'automatique'}
    Done "$($nic.Name) · $Family · DNS $label."
}
function Updates {
    $path='HKLM:\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings'
    if(!(Test-Path $path)){throw 'Paramètres Windows Update introuvables.'}
    $start=[DateTime]::UtcNow
    if($Operation -eq 'Pause' -and $Days -notin 7,14,21,28,35){throw 'Durée non valide.'}
    $end=$start.AddDays($Days)
    $keys='PauseUpdatesStartTime','PauseUpdatesExpiryTime','PauseFeatureUpdatesStartTime','PauseFeatureUpdatesEndTime','PauseQualityUpdatesStartTime','PauseQualityUpdatesEndTime'
    $before=@{}
    foreach($k in $keys){$before[$k]=ReadValue $path $k}
    try{
        foreach($k in $keys){
            if($Operation -eq 'Resume'){
                if($null -ne $before[$k]){Remove-ItemProperty -LiteralPath $path -Name $k}
            }else{
                $date=if($k -like '*StartTime'){$start}else{$end}
                SetValue $path $k ($date.ToString('yyyy-MM-ddTHH:mm:ssZ')) String
            }
        }
    }catch{
        $err=$_.Exception.Message
        foreach($k in $keys){
            if($null -eq $before[$k]){Remove-ItemProperty -LiteralPath $path -Name $k -ErrorAction SilentlyContinue}
            else{SetValue $path $k $before[$k] String}
        }
        throw $err
    }
    if($Operation -eq 'Resume'){Done 'Demande de reprise enregistrée. Vérifiez Windows Update.'}
    else{Done "Pause demandée jusqu au $($end.ToLocalTime().ToString('dd/MM/yyyy HH:mm')). Vérifiez Windows Update après actualisation."}
}
function Privacy {
    $key='ConfidentialitePlus'
    $items=@(
        @{Path='HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection';Name='DoNotShowFeedbackNotifications';Value=1},
        @{Path='HKLM:\SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo';Name='DisabledByGroupPolicy';Value=1},
        @{Path='HKLM:\SOFTWARE\Policies\Microsoft\Windows\System';Name='PublishUserActivities';Value=0},
        @{Path='HKLM:\SOFTWARE\Policies\Microsoft\Windows\System';Name='UploadUserActivities';Value=0}
    )
    $saved=ReadValue $root $key
    if($Operation -eq 'UndoPrivacy' -and !$saved){throw 'Aucun état initial disponible.'}
    $previous=@{}
    foreach($item in $items){
        $v=ReadValue $item.Path $item.Name
        if($null -ne $v -and ($v -isnot [int] -or $v -notin 0,1)){throw "Stratégie non reconnue : $($item.Name)"}
        $previous[$item.Name]=$v
    }
    if(!$saved){Snapshot $key $previous;$saved=ReadValue $root $key}
    $original=ConvertFrom-Json -InputObject $saved
    foreach($item in $items){
        $name=$item.Name
        if($original.PSObject.Properties.Name -notcontains $name){throw 'Sauvegarde incomplète.'}
        if($previous[$name] -ne $item.Value -and $previous[$name] -ne $original.$name){throw "Stratégie modifiée en dehors du logiciel : $name"}
    }
    foreach($item in $items){
        $name=$item.Name
        if($Operation -eq 'Privacy'){SetValue $item.Path $name $item.Value DWord}
        elseif($null -eq $original.$name){
            if($null -ne $previous[$name]){Remove-ItemProperty -LiteralPath $item.Path -Name $name}
        }else{SetValue $item.Path $name $original.$name DWord}
    }
    if($Operation -eq 'UndoPrivacy'){Remove-ItemProperty -LiteralPath $root -Name $key;Done 'Stratégies initiales restaurées.'}
    else{Done 'Réglages de confidentialité enregistrés. Redémarrage conseillé.'}
}
try{
    if($Operation -in 'Block','Allow','Rules'){Firewall}
    elseif($Operation -in 'Auto','Dns','Restore'){Dns}
    elseif($Operation -in 'Pause','Resume'){Updates}
    else{Privacy}
}catch{
    '@@RESULT|FAIL|NOREBOOT|'+($_.Exception.Message -replace '[\r\n|]+',' ')
    exit 1
}
