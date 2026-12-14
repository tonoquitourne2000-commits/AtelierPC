using System.Globalization;
using System.Text.Json;
using AtelierPC.Core.Execution;

namespace AtelierPC.Core.Disks;

/// <summary>État de santé d'un disque, du meilleur au pire.</summary>
public enum DiskHealth
{
    Inconnu,
    Bon,
    Prudence,
    Mauvais,
}

/// <summary>Attribut SMART d'un disque SATA (ATA).</summary>
public sealed record SmartAttribute(int Id, string Name, string FrenchName, int Value, int Worst, int Threshold, long Raw, string RawText, bool Prefailure, string? WhenFailed)
{
    /// <summary>Valeur normalisée passée sous le seuil (le disque juge lui-même l'attribut défaillant).</summary>
    public bool BelowThreshold => Threshold > 0 && Value > 0 && Value <= Threshold;
}

/// <summary>Journal de santé NVMe.</summary>
public sealed record NvmeHealth(int CriticalWarning, int AvailableSpare, int SpareThreshold, int PercentageUsed,
    long DataUnitsRead, long DataUnitsWritten, long UnsafeShutdowns, long MediaErrors, long ErrorLogEntries)
{
    /// <summary>Une « unité de données » NVMe vaut 1000 secteurs de 512 octets.</summary>
    public const long DataUnitBytes = 512_000;
    public double TerabytesWritten => DataUnitsWritten * (double)DataUnitBytes / 1e12;
    public double TerabytesRead => DataUnitsRead * (double)DataUnitBytes / 1e12;

    /// <summary>Champs absents (ou invalides) dans la sortie de smartctl : leur valeur ci-dessus n'est qu'une valeur par défaut.</summary>
    public string[] Missing { get; init; } = Array.Empty<string>();
    public bool Has(string field) => !Missing.Contains(field);
    /// <summary>Les trois indicateurs indispensables à l'évaluation sont présents.</summary>
    public bool Complete => Has("critical_warning") && Has("percentage_used") && Has("media_errors");
}

/// <summary>Données SMART d'un disque, lues dans la sortie JSON de smartctl.</summary>
public sealed class SmartReport
{
    public string DeviceName { get; init; } = string.Empty;
    public string DeviceType { get; init; } = string.Empty;
    public string Protocol { get; init; } = string.Empty;
    public string? Model { get; init; }
    public string? Serial { get; init; }
    public string? Firmware { get; init; }
    public long CapacityBytes { get; init; }
    /// <summary>Vitesse de rotation en tr/min ; 0 = SSD ; null = inconnue.</summary>
    public int? RotationRate { get; init; }
    public bool? SmartPassed { get; init; }
    public int? TemperatureC { get; init; }
    public long? PowerOnHours { get; init; }
    public long? PowerCycles { get; init; }
    public IReadOnlyList<SmartAttribute> Attributes { get; init; } = Array.Empty<SmartAttribute>();
    public NvmeHealth? Nvme { get; init; }
    /// <summary>Code de sortie de smartctl (masque de bits, voir <see cref="SmartParser.DescribeExitStatus"/>).</summary>
    public int ExitStatus { get; init; }
    public IReadOnlyList<string> Messages { get; init; } = Array.Empty<string>();

    public bool IsNvme => Protocol.Equals("NVMe", StringComparison.OrdinalIgnoreCase) || Nvme is not null;
    public bool IsSsd => IsNvme || RotationRate == 0;
    public string MediaLabel => IsNvme ? "SSD NVMe" : RotationRate switch { 0 => "SSD SATA", > 0 => $"Disque dur {RotationRate} tr/min", _ => "Disque" };

    public SmartAttribute? Attribute(int id) => Attributes.FirstOrDefault(a => a.Id == id);
}

/// <summary>Résultat de l'évaluation : état, durée de vie restante estimée, raisons en français.</summary>
public sealed record SmartEvaluation(DiskHealth Health, int? LifePercent, double? TerabytesWritten, IReadOnlyList<string> Reasons, IReadOnlyList<string> Advice)
{
    public string HealthLabel => SmartEvaluator.Label(Health);
}

/// <summary>Analyse de la sortie JSON de smartctl (option -j, smartmontools 7.x).</summary>
public static class SmartParser
{
    public sealed record ScannedDevice(string Name, string Type, string? Protocol, string? InfoName);

    /// <summary>« smartctl --scan-open -j » → liste des disques détectés.</summary>
    public static IReadOnlyList<ScannedDevice> ParseScan(string json)
    {
        var list = new List<ScannedDevice>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("devices", out var devices) || devices.ValueKind != JsonValueKind.Array) return list;
            foreach (var d in devices.EnumerateArray())
            {
                var name = Str(d, "name");
                var type = Str(d, "type");
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(type)) continue;
                // « --scan-open » signale les disques qu'il n'a pas pu ouvrir.
                if (d.TryGetProperty("open_error", out _)) continue;
                list.Add(new ScannedDevice(name!, type!, Str(d, "protocol"), Str(d, "info_name")));
            }
        }
        catch (JsonException) { }
        return list;
    }

    /// <summary>« smartctl -j -a … » → rapport. Null si la sortie n'est pas un JSON exploitable.</summary>
    public static SmartReport? ParseReport(string json, int exitStatus)
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException) { return null; }
        using (doc)
        {
            var r = doc.RootElement;
            if (r.ValueKind != JsonValueKind.Object) return null;

            var messages = new List<string>();
            if (r.TryGetProperty("smartctl", out var sc) && sc.TryGetProperty("messages", out var msgs) && msgs.ValueKind == JsonValueKind.Array)
                foreach (var m in msgs.EnumerateArray())
                    if (Str(m, "string") is { } t) messages.Add(t);

            string name = string.Empty, type = string.Empty, protocol = string.Empty;
            if (r.TryGetProperty("device", out var dev))
            {
                name = Str(dev, "name") ?? string.Empty;
                type = Str(dev, "type") ?? string.Empty;
                protocol = Str(dev, "protocol") ?? string.Empty;
            }

            var attrs = new List<SmartAttribute>();
            if (r.TryGetProperty("ata_smart_attributes", out var ata) && ata.TryGetProperty("table", out var table) && table.ValueKind == JsonValueKind.Array)
            {
                foreach (var a in table.EnumerateArray())
                {
                    int id = Int(a, "id") ?? 0;
                    if (id <= 0) continue;
                    string an = Str(a, "name") ?? $"Attribut {id}";
                    long raw = 0;
                    string rawText = string.Empty;
                    if (a.TryGetProperty("raw", out var rawEl))
                    {
                        raw = Long(rawEl, "value") ?? 0;
                        rawText = Str(rawEl, "string") ?? raw.ToString(CultureInfo.InvariantCulture);
                    }
                    bool prefail = a.TryGetProperty("flags", out var fl) && fl.TryGetProperty("prefailure", out var pf) && pf.ValueKind == JsonValueKind.True;
                    string? whenFailed = Str(a, "when_failed");
                    attrs.Add(new SmartAttribute(id, an, SmartAttributeNames.French(id, an), Int(a, "value") ?? 0, Int(a, "worst") ?? 0,
                        Int(a, "thresh") ?? 0, raw, rawText, prefail, string.IsNullOrWhiteSpace(whenFailed) ? null : whenFailed));
                }
            }

            NvmeHealth? nvme = null;
            if (r.TryGetProperty("nvme_smart_health_information_log", out var nv) && nv.ValueKind == JsonValueKind.Object)
            {
                var nvLog = nv;
                nvme = new NvmeHealth(
                    Int(nv, "critical_warning") ?? 0, Int(nv, "available_spare") ?? 100, Int(nv, "available_spare_threshold") ?? 0,
                    Int(nv, "percentage_used") ?? 0, Long(nv, "data_units_read") ?? 0, Long(nv, "data_units_written") ?? 0,
                    Long(nv, "unsafe_shutdowns") ?? 0, Long(nv, "media_errors") ?? 0, Long(nv, "num_err_log_entries") ?? 0)
                {
                    Missing = NvmeFields.Where(k => Long(nvLog, k) is not long v || v < 0
                        || (k is "critical_warning" or "available_spare" or "available_spare_threshold" or "percentage_used" && Int(nvLog, k) is null)).ToArray(),
                };
            }

            bool? passed = r.TryGetProperty("smart_status", out var st) && st.TryGetProperty("passed", out var p)
                ? p.ValueKind == JsonValueKind.True ? true : p.ValueKind == JsonValueKind.False ? false : null
                : null;

            int? temp = r.TryGetProperty("temperature", out var te) ? Int(te, "current") : null;
            long? hours = r.TryGetProperty("power_on_time", out var pot) ? Long(pot, "hours") : null;
            long capacity = r.TryGetProperty("user_capacity", out var uc) ? Long(uc, "bytes") ?? 0 : 0;
            if (capacity == 0 && r.TryGetProperty("nvme_total_capacity", out var ntc) && ntc.ValueKind == JsonValueKind.Number) capacity = ntc.GetInt64();

            return new SmartReport
            {
                DeviceName = name,
                DeviceType = type,
                Protocol = protocol,
                Model = Str(r, "model_name") ?? Str(r, "model_family"),
                Serial = Str(r, "serial_number"),
                Firmware = Str(r, "firmware_version"),
                CapacityBytes = capacity,
                RotationRate = Int(r, "rotation_rate"),
                SmartPassed = passed,
                TemperatureC = temp ?? (nvme is null ? null : Int(nv, "temperature")),
                PowerOnHours = hours ?? (nvme is null ? null : Long(nv, "power_on_hours")),
                PowerCycles = Long(r, "power_cycle_count") ?? (nvme is null ? null : Long(nv, "power_cycles")),
                Attributes = attrs,
                Nvme = nvme,
                ExitStatus = exitStatus,
                Messages = messages,
            };
        }
    }

    private static readonly string[] NvmeFields =
    {
        "critical_warning", "available_spare", "available_spare_threshold", "percentage_used",
        "data_units_read", "data_units_written", "unsafe_shutdowns", "media_errors", "num_err_log_entries",
    };

    /// <summary>Signification des bits du code de sortie de smartctl.</summary>
    public static IReadOnlyList<string> DescribeExitStatus(int status)
    {
        var list = new List<string>();
        if ((status & 1) != 0) list.Add("Ligne de commande refusée par smartctl.");
        if ((status & 2) != 0) list.Add("Disque impossible à ouvrir (adaptateur USB non compatible SMART ?).");
        if ((status & 4) != 0) list.Add("Une commande SMART a échoué ou les données sont incohérentes.");
        if ((status & 8) != 0) list.Add("Le disque se déclare DÉFAILLANT (état SMART).");
        if ((status & 16) != 0) list.Add("Un attribut critique est sous son seuil de défaillance.");
        if ((status & 32) != 0) list.Add("Un attribut est déjà passé sous son seuil par le passé.");
        if ((status & 64) != 0) list.Add("Le journal d'erreurs du disque contient des erreurs.");
        if ((status & 128) != 0) list.Add("Le journal des autotests contient des échecs.");
        return list;
    }

    /// <summary>Vrai si le code de sortie empêche toute lecture (bits 0 et 1).</summary>
    public static bool IsFatal(int status) => (status & 3) != 0;

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int? Int(JsonElement e, string name)
    {
        var l = Long(e, name);
        return l is null ? null : (int)Math.Clamp(l.Value, int.MinValue, int.MaxValue);
    }

    private static long? Long(JsonElement e, string name)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.Number) return null;
        if (v.TryGetInt64(out var l)) return l;
        // Valeurs NVMe sur 128 bits : smartctl les écrit parfois comme nombres très grands.
        return v.TryGetDouble(out var d) ? (long)Math.Min(d, long.MaxValue) : null;
    }
}

/// <summary>
/// Évaluation de la santé, sur le modèle des règles de CrystalDiskInfo :
/// tout secteur réalloué, en attente ou irrécupérable rend « Prudence » ;
/// un état SMART défaillant, un attribut sous le seuil ou un avertissement critique NVMe rend « Mauvais ».
/// </summary>
public static class SmartEvaluator
{
    // Attributs SATA indiquant la durée de vie restante d'un SSD (valeur normalisée = % restant).
    private static readonly int[] LifeAttributes = { 231, 233, 202, 169, 177, 173 };

    public static string Label(DiskHealth h) => h switch
    {
        DiskHealth.Bon => "Bon",
        DiskHealth.Prudence => "Prudence",
        DiskHealth.Mauvais => "Mauvais",
        _ => "Inconnu",
    };

    public static SmartEvaluation Evaluate(SmartReport r)
    {
        var reasons = new List<string>();
        var advice = new List<string>();
        var health = DiskHealth.Bon;

        void Worse(DiskHealth h, string reason)
        {
            if (h > health) health = h;
            reasons.Add(reason);
        }

        if (r.SmartPassed == false) Worse(DiskHealth.Mauvais, "Le disque se déclare lui-même défaillant (état SMART : ÉCHEC).");
        if ((r.ExitStatus & 8) != 0 && r.SmartPassed != false) Worse(DiskHealth.Mauvais, "smartctl signale un disque défaillant.");

        foreach (var a in r.Attributes.Where(a => a.BelowThreshold))
            Worse(a.Prefailure ? DiskHealth.Mauvais : DiskHealth.Prudence, $"{a.FrenchName} (#{a.Id}) sous son seuil de défaillance ({a.Value} ≤ {a.Threshold}).");

        void CountAttr(int id, string what)
        {
            if (r.Attribute(id) is { Raw: > 0 } a)
                Worse(DiskHealth.Prudence, $"{a.Raw.ToString("N0", CultureInfo.GetCultureInfo("fr-FR"))} {what} (#{id}).");
        }
        CountAttr(5, "secteur(s) réalloué(s)");
        CountAttr(197, "secteur(s) en attente de réallocation");
        CountAttr(198, "secteur(s) irrécupérable(s)");
        if (!r.IsSsd) CountAttr(10, "tentative(s) de redémarrage du moteur");

        int? life = null;
        double? tbw = null;
        if (r.Nvme is { } n)
        {
            if (n.Has("percentage_used")) life = Math.Clamp(100 - n.PercentageUsed, 0, 100);
            if (n.Has("data_units_written")) tbw = n.TerabytesWritten;
            if (n.CriticalWarning != 0) Worse(DiskHealth.Mauvais, $"Avertissement critique NVMe ({DescribeCriticalWarning(n.CriticalWarning)}).");
            if (n.SpareThreshold > 0 && n.AvailableSpare < n.SpareThreshold) Worse(DiskHealth.Mauvais, $"Réserve de cellules épuisée ({n.AvailableSpare} % < seuil {n.SpareThreshold} %).");
            if (n.PercentageUsed >= 100) Worse(DiskHealth.Mauvais, $"Durée de vie prévue par le fabricant dépassée ({n.PercentageUsed} % utilisés).");
            else if (n.PercentageUsed >= 90) Worse(DiskHealth.Prudence, $"Usure élevée : {n.PercentageUsed} % de la durée de vie prévue.");
            if (n.MediaErrors > 0) Worse(DiskHealth.Prudence, $"{n.MediaErrors} erreur(s) de données irrécupérable(s) enregistrée(s).");
        }
        else if (r.IsSsd)
        {
            var lifeAttr = LifeAttributes.Select(r.Attribute).FirstOrDefault(a => a is not null && a.Value is > 0 and <= 100);
            if (lifeAttr is not null)
            {
                life = lifeAttr.Value;
                if (life <= 10) Worse(DiskHealth.Prudence, $"Durée de vie restante estimée faible : {life} %.");
            }
            tbw = AtaTerabytesWritten(r);
        }

        if (r.TemperatureC is { } t)
        {
            int limit = r.IsSsd ? 70 : 55;
            if (t >= limit) Worse(DiskHealth.Prudence, $"Température élevée : {t} °C.");
        }

        // « Bon » n'est affirmé que si les données permettent de le dire.
        if (health == DiskHealth.Bon && (r.Nvme is { Complete: false } || (r.Attributes.Count == 0 && r.Nvme is null && r.SmartPassed is null)))
        {
            health = DiskHealth.Inconnu;
            reasons.Add("Données SMART incomplètes ou indisponibles (souvent un boîtier ou adaptateur USB).");
        }

        switch (health)
        {
            case DiskHealth.Mauvais:
                advice.Add("Sauvegarder ou cloner les données immédiatement, puis remplacer le disque.");
                advice.Add("Éviter toute écriture et tout CHKDSK : chaque accès peut aggraver l'état du disque.");
                break;
            case DiskHealth.Prudence:
                advice.Add("Sauvegarder les données du client et surveiller l'évolution (relancer l'analyse dans quelques semaines).");
                if (r.Attribute(197) is { Raw: > 0 } || r.Attribute(198) is { Raw: > 0 })
                    advice.Add("Secteurs instables : privilégier un clonage avant toute réparation.");
                break;
        }

        return new SmartEvaluation(health, life, tbw, reasons, advice);
    }

    /// <summary>Volume écrit sur un SSD SATA, quand l'unité de l'attribut est connue.</summary>
    public static double? AtaTerabytesWritten(SmartReport r)
    {
        foreach (var a in r.Attributes)
        {
            switch (a.Name)
            {
                case "Total_LBAs_Written": return a.Raw * 512.0 / 1e12;
                case "Host_Writes_32MiB": return a.Raw * 32.0 * 1024 * 1024 / 1e12;
                case "Host_Writes_GiB":
                case "Lifetime_Writes_GiB":
                case "Total_Writes_GiB": return a.Raw * 1024.0 * 1024 * 1024 / 1e12;
            }
        }
        return null;
    }

    public static string DescribeCriticalWarning(int w)
    {
        var parts = new List<string>();
        if ((w & 1) != 0) parts.Add("réserve faible");
        if ((w & 2) != 0) parts.Add("température hors limites");
        if ((w & 4) != 0) parts.Add("fiabilité dégradée");
        if ((w & 8) != 0) parts.Add("passé en lecture seule");
        if ((w & 16) != 0) parts.Add("sauvegarde de la mémoire volatile défaillante");
        return parts.Count == 0 ? $"code {w}" : string.Join(", ", parts);
    }
}

/// <summary>Noms français des attributs SMART courants.</summary>
public static class SmartAttributeNames
{
    private static readonly Dictionary<int, string> Names = new()
    {
        [1] = "Taux d'erreurs de lecture",
        [2] = "Performance de débit",
        [3] = "Temps de démarrage du moteur",
        [4] = "Démarrages / arrêts du moteur",
        [5] = "Secteurs réalloués",
        [7] = "Taux d'erreurs de positionnement",
        [8] = "Performance de positionnement",
        [9] = "Heures de fonctionnement",
        [10] = "Tentatives de redémarrage du moteur",
        [11] = "Tentatives de recalibrage",
        [12] = "Cycles d'alimentation",
        [170] = "Blocs de réserve disponibles",
        [171] = "Échecs de programmation",
        [172] = "Échecs d'effacement",
        [173] = "Usure moyenne des cellules",
        [174] = "Coupures de courant inattendues",
        [175] = "Échecs de programmation (pire puce)",
        [177] = "Niveau d'usure",
        [179] = "Blocs de réserve utilisés",
        [181] = "Échecs de programmation (total)",
        [182] = "Échecs d'effacement (total)",
        [183] = "Rétrogradations de liaison SATA",
        [184] = "Erreurs de bout en bout",
        [187] = "Erreurs non corrigées signalées",
        [188] = "Commandes expirées",
        [189] = "Écritures à hauteur excessive",
        [190] = "Température du flux d'air",
        [191] = "Chocs détectés",
        [192] = "Arrêts brutaux (rétractions de tête)",
        [193] = "Cycles de chargement / déchargement",
        [194] = "Température",
        [195] = "Erreurs corrigées par ECC",
        [196] = "Événements de réallocation",
        [197] = "Secteurs en attente de réallocation",
        [198] = "Secteurs irrécupérables",
        [199] = "Erreurs de transfert (câble / interface)",
        [200] = "Taux d'erreurs d'écriture",
        [202] = "Durée de vie restante",
        [206] = "Hauteur de vol de la tête",
        [220] = "Décalage des plateaux",
        [225] = "Écritures de l'hôte",
        [226] = "Temps de chargement",
        [230] = "Amplitude de la tête",
        [231] = "Durée de vie restante du SSD",
        [232] = "Réserve disponible",
        [233] = "Indicateur d'usure",
        [234] = "Lectures / écritures cumulées",
        [235] = "Blocs de réserve correctement utilisés",
        [240] = "Heures de vol de la tête",
        [241] = "Volume total écrit",
        [242] = "Volume total lu",
    };

    public static string French(int id, string englishName) =>
        Names.TryGetValue(id, out var fr) ? fr : englishName.Replace('_', ' ');
}

/// <summary>Accès à smartctl.exe et repli quand il est absent.</summary>
public static class SmartService
{
    public const string RelativePath = @"Outils\smartmontools\smartctl.exe";

    public static string? FindSmartctl(Config.KitPaths paths)
    {
        var p = paths.Resolve(RelativePath);
        return File.Exists(p) ? p : null;
    }

    public static async Task<IReadOnlyList<SmartParser.ScannedDevice>> ScanAsync(ActionContext ctx, string smartctl)
    {
        var o = await ctx.Exec(new ProcessSpec(smartctl, new[] { "--scan-open", "-j" }) { ReadOnly = true, QuietOutput = true, Encoding = OutputEncoding.Utf8, Timeout = TimeSpan.FromMinutes(2) }).ConfigureAwait(false);
        return SmartParser.ParseScan(o.Text);
    }

    public static async Task<SmartReport?> ReadAsync(ActionContext ctx, string smartctl, SmartParser.ScannedDevice device)
    {
        var args = new List<string> { "-j", "-a", "-d", device.Type, device.Name };
        var o = await ctx.Exec(new ProcessSpec(smartctl, args) { ReadOnly = true, QuietOutput = true, Encoding = OutputEncoding.Utf8, Timeout = TimeSpan.FromMinutes(2) }).ConfigureAwait(false);
        if (SmartParser.IsFatal(o.ExitCode)) return null;
        return SmartParser.ParseReport(o.Text, o.ExitCode);
    }

    /// <summary>Lit tous les disques détectés.</summary>
    public static async Task<IReadOnlyList<SmartReport>> ReadAllAsync(ActionContext ctx, string smartctl)
    {
        var list = new List<SmartReport>();
        foreach (var d in await ScanAsync(ctx, smartctl).ConfigureAwait(false))
        {
            ctx.Token.ThrowIfCancellationRequested();
            var r = await ReadAsync(ctx, smartctl, d).ConfigureAwait(false);
            if (r is not null) list.Add(r);
        }
        return list;
    }
}
