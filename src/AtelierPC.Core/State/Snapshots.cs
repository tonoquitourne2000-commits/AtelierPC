using AtelierPC.Core.Config;
using AtelierPC.Core.Logging;

namespace AtelierPC.Core.State;

/// <summary>
/// État d'origine du poste, sauvegardé sur la clé AVANT d'activer le mode labo,
/// pour pouvoir le restaurer exactement (même après un redémarrage).
/// Une valeur null signifie « absente / inconnue » : elle n'est pas modifiée au retour.
/// </summary>
public sealed class LabSnapshot
{
    public string MachineName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string Technician { get; set; } = string.Empty;

    /// <summary>Valeur de HKLM\…\mountmgr\NoAutoMount (1 = montage automatique désactivé). Null = absente (activé).</summary>
    public uint? NoAutoMount { get; set; }

    /// <summary>HKLM\…\partmgr\Parameters\SanPolicy (1 OnlineAll, 2 OfflineShared, 3 OfflineAll, 4 OfflineInternal). Null = absente.</summary>
    public uint? SanPolicy { get; set; }

    public bool? TrimNtfsDisabled { get; set; }
    public bool? TrimRefsDisabled { get; set; }

    public Guid? PowerScheme { get; set; }
    /// <summary>Mise en veille sur secteur, en secondes (0 = jamais).</summary>
    public uint? StandbyAcSeconds { get; set; }
    /// <summary>Arrêt des disques sur secteur, en secondes (0 = jamais).</summary>
    public uint? DiskAcSeconds { get; set; }
}

/// <summary>État d'origine avant le profil « Performances sur secteur ».</summary>
public sealed class PerformanceSnapshot
{
    public string MachineName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public Guid? PowerScheme { get; set; }
    public uint? StandbyAcSeconds { get; set; }
    public uint? DiskAcSeconds { get; set; }
}

public static class SanPolicyNames
{
    public static string Describe(uint? value) => value switch
    {
        null => "Par défaut (OnlineAll)",
        1 => "OnlineAll",
        2 => "OfflineShared",
        3 => "OfflineAll",
        4 => "OfflineInternal",
        _ => $"Inconnue ({value})",
    };

    /// <summary>
    /// Argument diskpart « san policy=… » correspondant. Absente = OnlineAll (défaut des Windows clients).
    /// La valeur 4 (OfflineInternal) n'existe pas dans diskpart : elle est restaurée par le Registre.
    /// </summary>
    public static string DiskpartArgument(uint? value) => value switch
    {
        2 => "offlineshared",
        3 => "offlineall",
        _ => "onlineall",
    };
}

/// <summary>Lecture / écriture des états sauvegardés dans le dossier Etat de la clé.</summary>
public sealed class StateStore
{
    private readonly KitPaths _paths;

    public StateStore(KitPaths paths) => _paths = paths;

    private string FileFor(string kind, string machine) =>
        Path.Combine(_paths.StateDir, $"{FileLogSink.SafeName(machine)}_{kind}.json");

    public string LabFile(string machine) => FileFor("labo", machine);
    public string PerformanceFile(string machine) => FileFor("performances", machine);

    public LabSnapshot? LoadLab(string machine) => Load<LabSnapshot>(LabFile(machine));
    public void SaveLab(LabSnapshot s) => JsonStore.Save(LabFile(s.MachineName), s);
    public void DeleteLab(string machine) => TryDelete(LabFile(machine));

    public PerformanceSnapshot? LoadPerformance(string machine) => Load<PerformanceSnapshot>(PerformanceFile(machine));
    public void SavePerformance(PerformanceSnapshot s) => JsonStore.Save(PerformanceFile(s.MachineName), s);
    public void DeletePerformance(string machine) => TryDelete(PerformanceFile(machine));

    private static T? Load<T>(string path) where T : class
    {
        if (!File.Exists(path)) return null;
        var r = JsonStore.Load<T>(path, () => null!);
        return r.Error is null ? r.Value : null;
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
