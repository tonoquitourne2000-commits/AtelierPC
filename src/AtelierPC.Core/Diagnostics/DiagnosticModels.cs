using System.Globalization;
using System.Text.Json;
using AtelierPC.Core.Config;

namespace AtelierPC.Core.Diagnostics;

/// <summary>Données relevées par FullDiagnostic.ps1. Chaque valeur est facultative.</summary>
public sealed class DiagnosticData
{
    public string? OsCaption { get; set; }
    public int? OsBuild { get; set; }
    public int? OsUbr { get; set; }
    public string? OsDisplayVersion { get; set; }
    public bool? IsWindows11 { get; set; }
    public string? InstallDate { get; set; }
    public double? UptimeHours { get; set; }
    public string? Manufacturer { get; set; }
    public string? Model { get; set; }
    public double? RamGb { get; set; }
    public bool? IsLaptop { get; set; }
    public bool? Activated { get; set; }
    public string? LastUpdate { get; set; }
    public string? PowerPlan { get; set; }
    public bool? PendingReboot { get; set; }

    public bool? Uefi { get; set; }
    public bool? SecureBoot { get; set; }
    public bool? TpmPresent { get; set; }
    public string? TpmVersion { get; set; }
    public bool? DefenderRealtime { get; set; }
    public int? DefenderSignatureAgeDays { get; set; }
    public List<AntivirusInfo> OtherAntivirus { get; set; } = new();
    public List<string>? FirewallOff { get; set; }
    public bool? UacEnabled { get; set; }
    public int? BitLockerProtection { get; set; }
    public bool? OemKeyPresent { get; set; }

    public string? CpuName { get; set; }
    public int? CpuCores { get; set; }
    public int? CpuThreads { get; set; }
    public int? CpuMaxMhz { get; set; }
    public List<RamModule> RamModules { get; set; } = new();
    public int? RamSlots { get; set; }
    public List<GpuInfo> Gpus { get; set; } = new();
    public List<VolumeInfo> Volumes { get; set; } = new();
    public string? SystemDrive { get; set; }

    public bool? BatteryPresent { get; set; }
    public long? BatteryDesignMwh { get; set; }
    public long? BatteryFullMwh { get; set; }
    public int? BatteryCycles { get; set; }
    public int? BatteryChargePercent { get; set; }

    public List<DeviceError> DevicesInError { get; set; } = new();
    public int? Crashes30d { get; set; }
    public int? UnexpectedShutdowns30d { get; set; }
    public int? WheaErrors30d { get; set; }
    public int? DiskErrors30d { get; set; }
    public int? AppCrashes30d { get; set; }
    public int? StartupCount { get; set; }
    public long? TempMb { get; set; }
    public bool? Internet { get; set; }

    /// <summary>Usure de la batterie : capacité actuelle / capacité d'origine, en %.</summary>
    public int? BatteryHealthPercent =>
        BatteryPresent == true && BatteryDesignMwh is > 0 && BatteryFullMwh is > 0
            ? (int)Math.Clamp(Math.Round(BatteryFullMwh.Value * 100.0 / BatteryDesignMwh.Value), 0, 100)
            : null;

    public VolumeInfo? SystemVolume =>
        Volumes.FirstOrDefault(v => string.Equals(v.Letter, SystemDrive, StringComparison.OrdinalIgnoreCase)) ?? Volumes.FirstOrDefault();

    public int? DaysSinceLastUpdate(DateTime today) =>
        LastUpdate is not null && DateTime.TryParse(LastUpdate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var d)
            ? Math.Max(0, (int)(today.Date - d.Date).TotalDays)
            : null;

    public bool HasActiveAntivirus => DefenderRealtime == true || OtherAntivirus.Any(a => a.Enabled);

    public static DiagnosticData? FromJson(string json)
    {
        try { return JsonSerializer.Deserialize<DiagnosticData>(json, JsonStore.Options); }
        catch (JsonException) { return null; }
    }
}

public sealed class AntivirusInfo
{
    public string Name { get; set; } = string.Empty;
    public bool Enabled { get; set; }
}

public sealed class RamModule
{
    public double CapacityGb { get; set; }
    public int SpeedMhz { get; set; }
    public string? Manufacturer { get; set; }
    public string? PartNumber { get; set; }
    public string? Slot { get; set; }
}

public sealed class GpuInfo
{
    public string Name { get; set; } = string.Empty;
    public string? DriverVersion { get; set; }
    public string? DriverDate { get; set; }
    public string? Status { get; set; }
    public int ErrorCode { get; set; }
}

public sealed class VolumeInfo
{
    public string Letter { get; set; } = string.Empty;
    public string? Label { get; set; }
    public string? FileSystem { get; set; }
    public double SizeGb { get; set; }
    public double FreeGb { get; set; }
    public string? Health { get; set; }
    public int FreePercent => SizeGb > 0 ? (int)Math.Round(FreeGb * 100 / SizeGb) : 0;
}

public sealed class DeviceError
{
    public string Name { get; set; } = string.Empty;
    public int Code { get; set; }

    /// <summary>Sens des codes d'erreur du Gestionnaire de périphériques les plus courants.</summary>
    public string Meaning => Code switch
    {
        1 => "pas configuré correctement",
        3 => "pilote endommagé ou mémoire insuffisante",
        10 => "ne peut pas démarrer",
        12 => "ressources insuffisantes",
        14 => "redémarrage nécessaire",
        18 => "pilote à réinstaller",
        19 => "configuration du Registre endommagée",
        24 => "absent ou mal installé",
        28 => "pilote non installé",
        31 => "pilote ne fonctionne pas correctement",
        39 => "pilote endommagé ou manquant",
        43 => "arrêté après avoir signalé un problème",
        48 => "pilote bloqué (incompatible)",
        52 => "signature du pilote non vérifiée",
        _ => $"erreur {Code}",
    };
}

/// <summary>Programme lancé au démarrage (Startup.ps1).</summary>
public sealed class StartupItem
{
    /// <summary>Identifiant de l'emplacement (HKCU_Run, HKLM_Run, HKLM_Run32, User_Folder, Common_Folder).</summary>
    public string Location { get; set; } = string.Empty;
    public string LocationLabel { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Command { get; set; } = string.Empty;
    public bool Enabled { get; set; }

    public static readonly string[] KnownLocations = { "HKCU_Run", "HKLM_Run", "HKLM_Run32", "User_Folder", "Common_Folder" };

    public static List<StartupItem> ListFromJson(string json)
    {
        try
        {
            json = json.Trim();
            if (json.Length == 0) return new List<StartupItem>();
            if (json.StartsWith('{')) json = "[" + json + "]";
            return (JsonSerializer.Deserialize<List<StartupItem>>(json, JsonStore.Options) ?? new List<StartupItem>())
                .Where(i => KnownLocations.Contains(i.Location) && !string.IsNullOrWhiteSpace(i.Name)).ToList();
        }
        catch (JsonException)
        {
            return new List<StartupItem>();
        }
    }
}

/// <summary>Compatibilité Windows 11 et version cible (Win11Check.ps1).</summary>
public sealed class Win11Info
{
    public int? Build { get; set; }
    public int? Ubr { get; set; }
    public bool? IsWindows11 { get; set; }
    public string? OsCaption { get; set; }
    public string? DisplayVersion { get; set; }
    public string? Edition { get; set; }
    public bool? Uefi { get; set; }
    public bool? SecureBootCapable { get; set; }
    public bool? SecureBootEnabled { get; set; }
    public bool? TpmPresent { get; set; }
    public string? TpmVersion { get; set; }
    public bool? TpmEnabled { get; set; }
    public string? CpuName { get; set; }
    public int? CpuCores { get; set; }
    public int? CpuMhz { get; set; }
    public bool? Cpu64 { get; set; }
    public double? RamGb { get; set; }
    public double? SystemDriveGb { get; set; }
    public double? SystemFreeGb { get; set; }
    public List<AppraiserResult> Appraiser { get; set; } = new();
    public int? PolicyTargetEnabled { get; set; }
    public string? PolicyProductVersion { get; set; }
    public string? PolicyTargetVersion { get; set; }

    public static Win11Info? FromJson(string json)
    {
        try { return JsonSerializer.Deserialize<Win11Info>(json, JsonStore.Options); }
        catch (JsonException) { return null; }
    }
}

public sealed class AppraiserResult
{
    public string Target { get; set; } = string.Empty;
    public string? UpgEx { get; set; }
    public string? RedReason { get; set; }
}
