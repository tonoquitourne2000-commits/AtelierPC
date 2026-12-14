namespace AtelierPC.Core.Bench;

/// <summary>Règles de sécurité thermique des tests de charge.</summary>
public static class ThermalGuard
{
    /// <summary>
    /// Vrai pour une température absolue. Les capteurs « marge avant TjMax » ou « distance to TjMax »
    /// donnent un écart et non une température : ils ne doivent jamais être comparés au seuil.
    /// </summary>
    public static bool Absolute(string name) =>
        !name.Contains("TjMax", StringComparison.OrdinalIgnoreCase)
        && !name.Contains("marge", StringComparison.OrdinalIgnoreCase)
        && !name.Contains("distance", StringComparison.OrdinalIgnoreCase);

    /// <summary>Carte graphique intégrée au processeur (même puce : sa chaleur se lit sur le boîtier du processeur).</summary>
    public static bool IsIntegrated(string adapter)
    {
        var a = adapter.Trim();
        bool intel = a.Contains("Intel", StringComparison.OrdinalIgnoreCase)
                     && (a.Contains("UHD", StringComparison.OrdinalIgnoreCase) || a.Contains("Iris", StringComparison.OrdinalIgnoreCase)
                         || a.Contains("HD Graphics", StringComparison.OrdinalIgnoreCase) || a.EndsWith("Graphics", StringComparison.OrdinalIgnoreCase));
        bool amd = a.Contains("AMD", StringComparison.OrdinalIgnoreCase)
                   && (a.Contains("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase) || a.Contains("Radeon Graphics", StringComparison.OrdinalIgnoreCase)
                       || a.Contains("Vega", StringComparison.OrdinalIgnoreCase) || a.Contains("Radeon(TM) Vega", StringComparison.OrdinalIgnoreCase))
                   && !a.Contains(" RX ", StringComparison.OrdinalIgnoreCase);
        return intel || amd;
    }

    /// <summary>
    /// Capteur du boîtier processeur utilisable à la place de la température d'une carte graphique intégrée
    /// qui n'en publie pas (même fabricant, capteur « boîtier » ou Tctl/Tdie).
    /// </summary>
    public static bool SharedPackage(string adapter, string processor, string sensor)
    {
        if (!IsIntegrated(adapter)) return false;
        bool sameVendor = (adapter.Contains("Intel", StringComparison.OrdinalIgnoreCase) && processor.Contains("Intel", StringComparison.OrdinalIgnoreCase))
                          || (adapter.Contains("AMD", StringComparison.OrdinalIgnoreCase) && processor.Contains("AMD", StringComparison.OrdinalIgnoreCase));
        return sameVendor && sensor is "Processeur (boîtier)" or "CPU Package" or "Cœur (Tctl/Tdie)" or "Core (Tctl/Tdie)";
    }

    /// <summary>
    /// Charge autorisée selon la température : coupure au seuil, division par deux à 5 °C du seuil,
    /// baisse progressive à 9 °C, maintien à 12 °C, puis remontée de 5 points vers la cible.
    /// </summary>
    public static int Adjust(int current, int target, double temp, int limit)
    {
        if (temp >= limit) return 0;
        if (temp >= limit - 5) return Math.Max(5, current / 2);
        if (temp >= limit - 9) return Math.Max(5, current - 5);
        if (temp >= limit - 12) return current;
        return Math.Min(target, current + 5);
    }
}
