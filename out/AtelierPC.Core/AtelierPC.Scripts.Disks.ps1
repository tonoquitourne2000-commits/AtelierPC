# AtelierPC - Liste des disques physiques (lecture seule).
# Sortie : une ligne « @@JSON|[...] ».
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

try {
    $list = foreach ($d in (Get-Disk | Sort-Object Number)) {
        $letters = ''
        try {
            $letters = (Get-Partition -DiskNumber $d.Number -ErrorAction Stop |
                Where-Object { $_.DriveLetter -and "$($_.DriveLetter)".Trim() } |
                ForEach-Object { "$($_.DriveLetter):" }) -join ' '
        } catch { }
        [ordered]@{
            number          = [int]$d.Number
            friendlyName    = "$($d.FriendlyName)".Trim()
            busType         = "$($d.BusType)"
            sizeGb          = [math]::Round($d.Size / 1GB, 1)
            sizeBytes       = [int64]$d.Size
            serialNumber    = "$($d.SerialNumber)".Trim()
            partitionStyle  = "$($d.PartitionStyle)"
            isOffline       = [bool]$d.IsOffline
            isReadOnly      = [bool]$d.IsReadOnly
            isSystem        = [bool]$d.IsSystem
            isBoot          = [bool]$d.IsBoot
            healthStatus    = "$($d.HealthStatus)"
            letters         = $letters
        }
    }
    '@@JSON|' + (ConvertTo-Json -InputObject @($list) -Compress -Depth 3)
} catch {
    '@@ERROR|Lecture des disques impossible : ' + $_.Exception.Message
    exit 1
}
