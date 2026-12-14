using System.Globalization;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;

namespace AtelierPC.Services;

/// <summary>Valeur d'un capteur à un instant donné.</summary>
public sealed record SensorSample(string Id, string Hardware, string HardwareKind, string Name, string Type, float? Value, float? Min, float? Max);

/// <summary>
/// Capteurs du PC (températures, fréquences, charges, ventilateurs, puissances) lus par LibreHardwareMonitor.
/// Les températures du processeur demandent le pilote PawnIO : sans lui, elles restent vides.
/// </summary>
public sealed class SensorService : IDisposable
{
    private readonly object _lock = new();
    private Computer? _computer;
    private Task<bool>? _opening;

    public string? Error { get; private set; }
    public double? CpuTemperature { get; private set; }
    public double? GpuTemperature { get; private set; }
    public DateTime? LastRead { get; private set; }

    /// <summary>Vrai si le pilote PawnIO (accès aux registres du processeur) est installé.</summary>
    public static bool PawnIoInstalled
    {
        get
        {
            try
            {
                using var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO");
                return k is not null;
            }
            catch (Exception) { return false; }
        }
    }

    public Task<bool> EnsureOpenAsync()
    {
        lock (_lock)
        {
            return _opening ??= Task.Run(() =>
            {
                try
                {
                    var c = new Computer
                    {
                        IsCpuEnabled = true,
                        IsGpuEnabled = true,
                        IsMemoryEnabled = true,
                        IsMotherboardEnabled = true,
                        IsBatteryEnabled = true,
                        IsStorageEnabled = false, // les disques sont lus par smartctl
                        IsNetworkEnabled = false,
                        IsControllerEnabled = false,
                    };
                    c.Open();
                    lock (_lock) _computer = c;
                    return true;
                }
                catch (Exception ex)
                {
                    Error = $"Lecture des capteurs impossible : {ex.Message}";
                    return false;
                }
            });
        }
    }

    /// <summary>Force une nouvelle tentative d'ouverture (après installation de PawnIO par exemple).</summary>
    public void Reset()
    {
        lock (_lock)
        {
            try { _computer?.Close(); } catch (Exception) { }
            _computer = null;
            _opening = null;
            Error = null;
        }
    }

    /// <summary>Relève tous les capteurs (à appeler hors du fil de l'interface).</summary>
    public IReadOnlyList<SensorSample> Read()
    {
        var list = new List<SensorSample>();
        lock (_lock)
        {
            if (_computer is null) return list;
            foreach (var hw in _computer.Hardware)
            {
                try
                {
                    hw.Update();
                    Collect(hw, hw, list);
                    foreach (var sub in hw.SubHardware)
                    {
                        sub.Update();
                        Collect(hw, sub, list);
                    }
                }
                catch (Exception)
                {
                    // Un composant qui ne répond pas ne doit pas empêcher la lecture des autres.
                }
            }
        }

        CpuTemperature = MaxOf(list, "cpu");
        GpuTemperature = MaxOf(list, "gpu", preferName: "GPU Core");
        LastRead = DateTime.Now;
        return list;
    }

    private static double? MaxOf(List<SensorSample> list, string kind, string? preferName = null)
    {
        var temps = list.Where(s => s.HardwareKind == kind && s.Type == "Temperature" && Core.Bench.ThermalGuard.Absolute(s.Name) && s.Value is > 0 and < 150).ToList();
        if (temps.Count == 0) return null;
        if (preferName is not null && temps.FirstOrDefault(t => t.Name.Equals(Core.Diagnostics.SensorNames.French(preferName), StringComparison.OrdinalIgnoreCase)) is { } p) return p.Value;
        var package = temps.FirstOrDefault(t => t.Name.Contains("boîtier", StringComparison.OrdinalIgnoreCase) || t.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase));
        return package?.Value ?? temps.Max(t => t.Value);
    }

    private static void Collect(IHardware root, IHardware hw, List<SensorSample> list)
    {
        var kind = KindOf(root.HardwareType);
        foreach (var s in hw.Sensors)
        {
            var type = s.SensorType.ToString();
            if (type is not ("Temperature" or "Load" or "Clock" or "Fan" or "Power" or "Voltage" or "Data" or "SmallData" or "Level" or "Control")) continue;
            list.Add(new SensorSample(s.Identifier.ToString(), root.Name, kind, Core.Diagnostics.SensorNames.French(s.Name), type, s.Value, s.Min, s.Max));
        }
    }

    /// <summary>Mémoire vidéo utilisée (Mio) par la carte <paramref name="adapter"/>, si le pilote la publie.</summary>
    public static double? VramUsedMiB(IEnumerable<SensorSample> samples, string adapter) =>
        samples.Where(s => s.HardwareKind == "gpu" && s.Type == "SmallData" && s.Value.HasValue
                           && s.Hardware.Trim().Equals(adapter.Trim(), StringComparison.OrdinalIgnoreCase)
                           && (s.Name.Contains("utilisée", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("Used", StringComparison.OrdinalIgnoreCase)))
               .Select(s => (double?)s.Value).Max();

    public static string KindOf(HardwareType t) => t switch
    {
        HardwareType.Cpu => "cpu",
        HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => "gpu",
        HardwareType.Memory => "ram",
        HardwareType.Battery => "battery",
        _ => "board",
    };

    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    public static string Format(string type, float? v) => v is not float x ? "—" : type switch
    {
        "Temperature" => $"{x.ToString("0", Fr)} °C",
        "Load" or "Control" or "Level" => $"{x.ToString("0", Fr)} %",
        "Clock" => x >= 1000 ? $"{(x / 1000).ToString("0.00", Fr)} GHz" : $"{x.ToString("0", Fr)} MHz",
        "Fan" => $"{x.ToString("0", Fr)} tr/min",
        "Power" => $"{x.ToString("0.0", Fr)} W",
        "Voltage" => $"{x.ToString("0.000", Fr)} V",
        "Data" => $"{x.ToString("0.0", Fr)} Go",
        "SmallData" => $"{x.ToString("0", Fr)} Mo",
        _ => x.ToString("0.##", Fr),
    };

    public static string TypeLabel(string type) => type switch
    {
        "Temperature" => "Températures",
        "Load" => "Charges",
        "Clock" => "Fréquences",
        "Fan" => "Ventilateurs",
        "Power" => "Puissances",
        "Voltage" => "Tensions",
        "Data" => "Mémoire",
        "SmallData" => "Mémoire vidéo",
        "Level" => "Niveaux",
        "Control" => "Commandes de ventilation",
        _ => type,
    };

    public void Dispose()
    {
        lock (_lock)
        {
            try { _computer?.Close(); } catch (Exception) { }
            _computer = null;
        }
    }
}
