using System.Globalization;
using System.Text.Json;
using AtelierPC.Core.Config;

namespace AtelierPC.Core.Info;

/// <summary>Fiche du poste, produite par le script SystemInfo.ps1.</summary>
public sealed class SystemSnapshot
{
    public string? ComputerName { get; set; }
    public string? Manufacturer { get; set; }
    public string? Model { get; set; }
    public string? SerialNumber { get; set; }
    public string? OsCaption { get; set; }
    public string? OsDisplayVersion { get; set; }
    public string? OsBuild { get; set; }
    public bool? OsActivated { get; set; }
    public string? LastBoot { get; set; }
    public string? LastUpdate { get; set; }
    public string? CpuName { get; set; }
    public int? CpuCores { get; set; }
    public int? CpuThreads { get; set; }
    public double? RamGb { get; set; }
    public string? SystemDiskModel { get; set; }
    public string? SystemDiskMedia { get; set; }
    public string? SystemDiskHealth { get; set; }
    public double? SystemDriveSizeGb { get; set; }
    public double? SystemDriveFreeGb { get; set; }
    /// <summary>Protection BitLocker du lecteur système : 0 désactivée, 1 activée, 2 inconnue, null = indisponible.</summary>
    public int? BitLockerProtection { get; set; }
    public bool? DefenderRealtime { get; set; }
    public string? DefenderSignatureDate { get; set; }
    public string? NetworkAdapter { get; set; }
    public string? IpAddress { get; set; }
    public string? Gateway { get; set; }
    public bool? InternetReachable { get; set; }
    public string? CurrentUser { get; set; }
    public string? ExplorerUser { get; set; }
    public bool? IsWindows11 { get; set; }

    public static SystemSnapshot? FromJson(string json)
    {
        try { return JsonSerializer.Deserialize<SystemSnapshot>(json, JsonStore.Options); }
        catch (JsonException) { return null; }
    }

    /// <summary>
    /// Vrai si la session Windows ouverte appartient à un autre compte que celui
    /// qui exécute AtelierPC (élévation avec un compte administrateur différent) :
    /// les réglages « utilisateur » s'appliqueraient alors au mauvais compte.
    /// </summary>
    public bool RunsAsDifferentUser =>
        !string.IsNullOrWhiteSpace(CurrentUser) && !string.IsNullOrWhiteSpace(ExplorerUser) &&
        !string.Equals(CurrentUser, ExplorerUser, StringComparison.OrdinalIgnoreCase);

    public double? SystemDriveFreePercent =>
        SystemDriveSizeGb is > 0 && SystemDriveFreeGb is { } f ? Math.Round(f / SystemDriveSizeGb.Value * 100) : null;

    public int? DaysSinceLastUpdate(DateTime today)
    {
        if (LastUpdate is null) return null;
        return DateTime.TryParse(LastUpdate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var d)
            ? Math.Max(0, (int)(today.Date - d.Date).TotalDays)
            : null;
    }
}

/// <summary>Disque physique, produit par le script Disks.ps1.</summary>
public sealed class DiskInfo
{
    public int Number { get; set; }
    public string? FriendlyName { get; set; }
    public string? BusType { get; set; }
    public double SizeGb { get; set; }
    public long SizeBytes { get; set; }
    public string? SerialNumber { get; set; }
    public string? PartitionStyle { get; set; }
    public bool IsOffline { get; set; }
    public bool IsReadOnly { get; set; }
    public bool IsSystem { get; set; }
    public bool IsBoot { get; set; }
    public string? HealthStatus { get; set; }
    public string? Letters { get; set; }

    /// <summary>Disque qui porte Windows : jamais manipulé par les actions de récupération.</summary>
    public bool IsProtectedSystemDisk => IsSystem || IsBoot;

    public static List<DiskInfo> ListFromJson(string json)
    {
        try
        {
            json = json.Trim();
            if (json.Length == 0) return new List<DiskInfo>();
            // ConvertTo-Json renvoie un objet seul (et non un tableau) quand il n'y a qu'un disque.
            if (json.StartsWith('{')) json = "[" + json + "]";
            return JsonSerializer.Deserialize<List<DiskInfo>>(json, JsonStore.Options) ?? new List<DiskInfo>();
        }
        catch (JsonException)
        {
            return new List<DiskInfo>();
        }
    }

    public string Describe() =>
        $"Disque {Number} · {FriendlyName ?? "Disque"} · {FormatSize(SizeGb)}{(string.IsNullOrWhiteSpace(BusType) ? "" : $" ({BusType})")}";

    public static string FormatSize(double gb) =>
        gb >= 1000 ? $"{(gb / 1000).ToString("0.#", CultureInfo.GetCultureInfo("fr-FR"))} To" : $"{Math.Round(gb)} Go";
}

/// <summary>Clé de récupération BitLocker, affichée à l'écran uniquement.</summary>
public sealed class RecoveryKeyInfo
{
    public string? MountPoint { get; set; }
    public string? KeyProtectorId { get; set; }
    public string? RecoveryPassword { get; set; }

    public static List<RecoveryKeyInfo> ListFromJson(string json)
    {
        try
        {
            json = json.Trim();
            if (json.Length == 0) return new List<RecoveryKeyInfo>();
            if (json.StartsWith('{')) json = "[" + json + "]";
            return JsonSerializer.Deserialize<List<RecoveryKeyInfo>>(json, JsonStore.Options) ?? new List<RecoveryKeyInfo>();
        }
        catch (JsonException)
        {
            return new List<RecoveryKeyInfo>();
        }
    }
}
