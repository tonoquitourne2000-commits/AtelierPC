using System.Globalization;
using System.Text.RegularExpressions;
using AtelierPC.Core.Actions;
using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Info;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Core.Reports;

namespace AtelierPC.Core.Disks;

/// <summary>Disque physique avec ses données SMART et leur évaluation.</summary>
public sealed record DiskHealthEntry(DiskInfo? Disk, SmartReport Smart, SmartEvaluation Evaluation)
{
    /// <summary>Évolution depuis le relevé précédent (suivi SMART).</summary>
    public string Trend { get; init; } = "";
    /// <summary>Dégradation détectée depuis le relevé précédent.</summary>
    public bool Alert { get; init; }
    public List<DrivePoint> History { get; init; } = new();

    public string Title => $"{(Disk is null ? "" : $"Disque {Disk.Number} · ")}{Smart.Model ?? Disk?.FriendlyName ?? Smart.DeviceName}";
}

/// <summary>Résultat de la lecture SMART de tous les disques, conservé dans Etat\&lt;PC&gt;_disques.json.</summary>
public sealed class DiskHealthSummary
{
    public DateTime Date { get; set; }
    public List<DiskHealthLine> Disks { get; set; } = new();
}

public sealed class DiskHealthLine
{
    public int? Number { get; set; }
    public string Model { get; set; } = string.Empty;
    public string Media { get; set; } = string.Empty;
    public DiskHealth Health { get; set; }
    public int? LifePercent { get; set; }
    public int? TemperatureC { get; set; }
    public bool IsSystem { get; set; }
    public bool IsSsd { get; set; }
    public bool IsNvme { get; set; }
    public List<string> Reasons { get; set; } = new();
}

/// <summary>Associe les disques vus par smartctl aux disques Windows.</summary>
public static partial class DiskMatcher
{
    [GeneratedRegex(@"^/dev/sd([a-z]+)$", RegexOptions.IgnoreCase)]
    private static partial Regex SdName();

    /// <summary>Sous Windows, smartctl nomme /dev/sda le disque physique 0, /dev/sdb le 1… (/dev/sdaa = 26).</summary>
    public static int? NumberFromDeviceName(string name)
    {
        var m = SdName().Match(name.Trim());
        if (!m.Success) return null;
        int n = 0;
        foreach (char c in m.Groups[1].Value.ToLowerInvariant()) n = n * 26 + (c - 'a' + 1);
        return n - 1;
    }

    public static string NormalizeSerial(string? s) =>
        new string((s ?? string.Empty).Where(char.IsAsciiLetterOrDigit).ToArray()).ToUpperInvariant();

    public static DiskInfo? Match(SmartReport r, IReadOnlyList<DiskInfo> disks)
    {
        var serial = NormalizeSerial(r.Serial);
        if (serial.Length >= 4)
        {
            var bySerial = disks.FirstOrDefault(d => NormalizeSerial(d.SerialNumber) == serial);
            if (bySerial is not null) return bySerial;
        }
        if (NumberFromDeviceName(r.DeviceName) is int n && disks.FirstOrDefault(d => d.Number == n) is { } byNumber)
            return byNumber;
        // Dernier recours : même modèle et même capacité, s'il n'y a qu'un seul candidat.
        var model = NormalizeSerial(r.Model);
        if (model.Length >= 4 && r.CapacityBytes > 0)
        {
            var candidates = disks.Where(d => NormalizeSerial(d.FriendlyName).Contains(model, StringComparison.Ordinal)
                                              && d.SizeBytes > 0 && Math.Abs(d.SizeBytes - r.CapacityBytes) <= r.CapacityBytes / 100).ToList();
            if (candidates.Count == 1) return candidates[0];
        }
        return null;
    }
}

/// <summary>Récupération : SMART, analyses de surface en lecture seule, rapports et sauvetage de données.</summary>
public static class DiskActions
{
    public const string SmartId = "smart-analyser";
    public const string QuickScanId = "surface-rapide";
    public const string FullScanId = "surface-complete";
    public const string RescueId = "sauvetage-donnees";

    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    public static IEnumerable<ActionDefinition> Create()
    {
        yield return new ActionDefinition
        {
            Id = SmartId,
            Title = "Santé SMART des disques",
            Description = "Lit les données SMART de tous les disques (SATA, NVMe et la plupart des boîtiers USB) : état, durée de vie restante, secteurs défectueux, température, heures d'utilisation. Crée un rapport HTML sur la clé.",
            Page = AppPage.Recuperation,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Analyser",
            EstimatedDuration = "Quelques secondes",
            Note = "Lecture seule : rien n'est écrit sur les disques.",
            Run = RunSmart,
        };
        yield return new ActionDefinition
        {
            Id = QuickScanId,
            Title = "Analyse de surface rapide",
            Description = "Lit un échantillon réparti sur toute la surface du disque choisi (plus le début et la fin) pour repérer les zones illisibles ou lentes. Crée un rapport HTML sur la clé.",
            Page = AppPage.Recuperation,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Analyser",
            Input = ActionInputKind.Disk,
            Cancellable = true,
            EstimatedDuration = "2 à 10 min",
            Note = "Lecture seule : aucune écriture, aucune réparation.",
            Run = ctx => RunSurface(ctx, ScanMode.Rapide),
        };
        yield return new ActionDefinition
        {
            Id = FullScanId,
            Title = "Analyse de surface complète",
            Description = "Lit toute la surface du disque choisi, bloc par bloc. Les zones illisibles sont notées sans insister, pour ne pas fatiguer un disque fragile.",
            Page = AppPage.Recuperation,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Analyser",
            Input = ActionInputKind.Disk,
            Cancellable = true,
            Confirmation = "L'analyse complète peut durer plusieurs heures sur un grand disque dur. Si le disque est très abîmé, sauvez d'abord les données importantes. Lancer l'analyse ?",
            EstimatedDuration = "30 min à plusieurs heures",
            Note = "Lecture seule : aucune écriture, aucune réparation.",
            Run = ctx => RunSurface(ctx, ScanMode.Complete),
        };
        yield return new ActionDefinition
        {
            Id = RescueId,
            Title = "Sauvetage de données",
            Description = "Copie un dossier (ou un disque entier) vers une destination sûre avec Robocopy : les fichiers illisibles sont passés après une seule nouvelle tentative et listés dans un journal.",
            Page = AppPage.Recuperation,
            Risk = RiskLevel.ModifieLeSysteme,
            RunLabel = "Choisir et copier",
            Input = ActionInputKind.FolderPair,
            Cancellable = true,
            EstimatedDuration = "Selon le volume",
            Note = "La source n'est jamais modifiée. La destination doit se trouver sur un autre disque.",
            Run = RunRescue,
        };
    }

    // --- SMART ----------------------------------------------------------------

    public static string SummaryFile(KitPaths paths, string machine) => Path.Combine(paths.StateDir, $"{FileLogSink.SafeName(machine)}_disques.json");

    public static DiskHealthSummary? LoadSummary(KitPaths paths, string machine)
    {
        var f = SummaryFile(paths, machine);
        if (!File.Exists(f)) return null;
        var r = JsonStore.Load<DiskHealthSummary>(f, () => null!);
        return r.Error is null ? r.Value : null;
    }

    /// <summary>Lit tous les disques et les associe aux disques Windows. Liste vide si smartctl est absent.</summary>
    public static async Task<List<DiskHealthEntry>> ReadHealth(ActionContext ctx, IReadOnlyList<DiskInfo>? disks = null)
    {
        var smartctl = SmartService.FindSmartctl(ctx.Paths);
        if (smartctl is null) return new List<DiskHealthEntry>();
        disks ??= await RecoveryActions.ReadDisks(ctx).ConfigureAwait(false);
        var list = new List<DiskHealthEntry>();
        foreach (var r in await SmartService.ReadAllAsync(ctx, smartctl).ConfigureAwait(false))
            list.Add(new DiskHealthEntry(DiskMatcher.Match(r, disks), r, SmartEvaluator.Evaluate(r)));
        return list.OrderBy(e => e.Disk?.Number ?? int.MaxValue).ToList();
    }

    public static DiskHealthSummary ToSummary(IEnumerable<DiskHealthEntry> entries, DateTime date) => new()
    {
        Date = date,
        Disks = entries.Select(e => new DiskHealthLine
        {
            Number = e.Disk?.Number,
            Model = e.Smart.Model ?? e.Disk?.FriendlyName ?? e.Smart.DeviceName,
            Media = e.Smart.MediaLabel,
            Health = e.Evaluation.Health,
            LifePercent = e.Evaluation.LifePercent,
            TemperatureC = e.Smart.TemperatureC,
            IsSystem = e.Disk?.IsProtectedSystemDisk ?? false,
            IsSsd = e.Smart.IsSsd,
            IsNvme = e.Smart.IsNvme,
            Reasons = e.Evaluation.Reasons.ToList(),
        }).ToList(),
    };

    public static async Task<ActionResult> RunSmart(ActionContext ctx)
    {
        if (SmartService.FindSmartctl(ctx.Paths) is null)
        {
            ctx.Warn($"smartctl.exe introuvable ({SmartService.RelativePath}) : lecture simplifiée par Windows.");
            var fallback = (await ctx.RunScript("DiskHealth.ps1", readOnly: true).ConfigureAwait(false)).ToActionResult("Santé des disques");
            return fallback.Status == ActionStatus.Echec ? fallback : ActionResult.Warning($"Outil SMART absent de la clé : seul l'état résumé de Windows a été lu. {fallback.Message}");
        }

        ctx.Step("Liste des disques");
        var disks = await RecoveryActions.ReadDisks(ctx).ConfigureAwait(false);
        ctx.Step("Lecture des données SMART");
        var entries = await ReadHealth(ctx, disks).ConfigureAwait(false);
        if (entries.Count == 0)
            return ActionResult.Warning("Aucun disque n'a répondu aux commandes SMART (adaptateur USB non compatible ou pilote RAID ?).");

        // Suivi dans le temps : un historique par disque (Etat\SuiviSMART), identifié par le PC et le n° de série.
        DriveTrend.Record(entries, ctx.Paths.StateDir, TrendIdentity(ctx.MachineName), ctx.Now());

        foreach (var e in entries)
        {
            var line = $"{e.Title} · {e.Smart.MediaLabel} · état {e.Evaluation.HealthLabel}"
                     + (e.Evaluation.LifePercent is int l ? $" · durée de vie {l} %" : "")
                     + (e.Smart.TemperatureC is int t ? $" · {t} °C" : "")
                     + (e.Smart.PowerOnHours is long h ? $" · {h.ToString("N0", Fr)} h" : "");
            switch (e.Evaluation.Health)
            {
                case DiskHealth.Mauvais: ctx.Error(line); break;
                case DiskHealth.Prudence: ctx.Warn(line); break;
                case DiskHealth.Inconnu: ctx.Warn(line); break;
                default: ctx.Ok(line); break;
            }
            foreach (var reason in e.Evaluation.Reasons) ctx.Info("  " + reason);
            if (e.Alert) ctx.Warn($"  Suivi : {e.Trend}");
            else if (!string.IsNullOrEmpty(e.Trend)) ctx.Info($"  Suivi : {e.Trend}");
        }

        var now = ctx.Now();
        JsonStore.Save(SummaryFile(ctx.Paths, ctx.MachineName), ToSummary(entries, now));
        string? report = null;
        try
        {
            report = SaveSmartReport(ctx, entries, now);
            ctx.Info($"Rapport : {report}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ctx.Warn($"Rapport non enregistré : {ex.Message}");
        }

        var bad = entries.Where(e => e.Evaluation.Health == DiskHealth.Mauvais).ToList();
        var careful = entries.Where(e => e.Evaluation.Health == DiskHealth.Prudence).ToList();
        ActionResult result = bad.Count > 0
            ? ActionResult.Warning($"{bad.Count} disque(s) en MAUVAIS état : {string.Join(", ", bad.Select(b => b.Title))}. Sauvegarder les données sans attendre.")
            : careful.Count > 0
                ? ActionResult.Warning($"{careful.Count} disque(s) à surveiller (prudence) : {string.Join(", ", careful.Select(b => b.Title))}.")
            : entries.Any(e => e.Alert || e.Evaluation.Health == DiskHealth.Inconnu)
                ? ActionResult.Warning("Évolution à vérifier ou données SMART incomplètes : voir le suivi de chaque disque.")
                : ActionResult.Ok($"{entries.Count} disque(s) analysé(s) : tous en bon état, aucune alerte SMART.");
        return result with { Data = entries, OutputPath = report };
    }

    /// <summary>Identité du poste pour le suivi SMART : nom + identifiant de l'installation Windows (vide si illisible).</summary>
    public static string TrendIdentity(string machine)
    {
        if (!OperatingSystem.IsWindows()) return machine;
        try
        {
            var guid = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", null) as string;
            return string.IsNullOrWhiteSpace(guid) ? string.Empty : $"{machine}|{guid}";
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    public static string SaveSmartReport(ActionContext ctx, IReadOnlyList<DiskHealthEntry> entries, DateTime now)
    {
        var html = new HtmlReport("Santé des disques", $"{ctx.MachineName} · technicien : {ctx.Technician}", ctx.Settings.Brand.Company);
        AppendSmart(html, entries);
        var path = Path.Combine(ctx.Paths.ReportFolder(ctx.MachineName, now), $"Sante_disques_{now:HHmmss}.html");
        return html.Save(path, now);
    }

    public static void AppendSmart(HtmlReport html, IReadOnlyList<DiskHealthEntry> entries)
    {
        foreach (var e in entries)
        {
            var s = e.Smart;
            html.Section(e.Title);
            html.Checks(new[]
            {
                new CheckItem("Disque", $"État : {e.Evaluation.HealthLabel}", ToStatus(e.Evaluation.Health),
                    e.Evaluation.Reasons.Count > 0 ? string.Join(" ", e.Evaluation.Reasons)
                        : e.Evaluation.Health == DiskHealth.Inconnu ? "Données non disponibles." : "Aucune anomalie SMART signalée.",
                    e.Evaluation.Advice.Count == 0 ? null : string.Join(" ", e.Evaluation.Advice)),
            });
            html.KeyValues(new (string, string?)[]
            {
                ("Suivi", string.IsNullOrEmpty(e.Trend) ? null : e.Trend),
                ("Type", s.MediaLabel),
                ("Modèle", s.Model),
                ("N° de série", s.Serial),
                ("Micrologiciel", s.Firmware),
                ("Capacité", s.CapacityBytes > 0 ? DiskInfo.FormatSize(s.CapacityBytes / 1e9) : null),
                ("Disque Windows", e.Disk is null ? null : $"Disque {e.Disk.Number}{(e.Disk.IsProtectedSystemDisk ? " (porte Windows)" : "")}{(string.IsNullOrWhiteSpace(e.Disk.Letters) ? "" : " · " + e.Disk.Letters)}"),
                ("Durée de vie restante", e.Evaluation.LifePercent is int l ? $"{l} %" : null),
                ("Volume écrit", e.Evaluation.TerabytesWritten is double tb ? $"{tb.ToString("0.0", Fr)} To" : null),
                ("Température", s.TemperatureC is int t ? $"{t} °C" : null),
                ("Heures de fonctionnement", s.PowerOnHours is long h ? $"{h.ToString("N0", Fr)} h ({(h / 24.0 / 365).ToString("0.0", Fr)} ans)" : null),
                ("Mises sous tension", s.PowerCycles?.ToString("N0", Fr)),
            });
            if (e.History.Count > 1)
                html.Table(new[] { "12 derniers relevés au plus · tiret = non disponible" },
                    e.History.TakeLast(12).Reverse().Select(x => ((IReadOnlyList<string>)new[] { x.Describe() }, (CheckStatus?)null)));
            if (s.Nvme is { } n)
            {
                (IReadOnlyList<string>, CheckStatus?) Row(string label, string field, Func<string> value, Func<CheckStatus?> status) =>
                    n.Has(field) ? (new[] { label, value() }, status()) : (new[] { label, "Non disponible" }, null);
                html.Table(new[] { "Indicateur NVMe", "Valeur" }, new[]
                {
                    Row("Avertissement critique", "critical_warning", () => n.CriticalWarning == 0 ? "Aucun" : SmartEvaluator.DescribeCriticalWarning(n.CriticalWarning), () => n.CriticalWarning == 0 ? CheckStatus.Ok : CheckStatus.Probleme),
                    n.Has("available_spare") && n.Has("available_spare_threshold")
                        ? (new[] { "Réserve disponible", $"{n.AvailableSpare} % (seuil {n.SpareThreshold} %)" }, n.AvailableSpare < n.SpareThreshold ? CheckStatus.Probleme : CheckStatus.Ok)
                        : (new[] { "Réserve disponible", "Non disponible" }, null),
                    Row("Usure (durée de vie prévue consommée)", "percentage_used", () => $"{n.PercentageUsed} %", () => n.PercentageUsed >= 90 ? CheckStatus.Attention : CheckStatus.Ok),
                    Row("Erreurs de données", "media_errors", () => n.MediaErrors.ToString("N0", Fr), () => n.MediaErrors > 0 ? CheckStatus.Attention : CheckStatus.Ok),
                    Row("Arrêts brutaux", "unsafe_shutdowns", () => n.UnsafeShutdowns.ToString("N0", Fr), () => null),
                    Row("Données lues", "data_units_read", () => $"{n.TerabytesRead.ToString("0.0", Fr)} To", () => null),
                    Row("Données écrites", "data_units_written", () => $"{n.TerabytesWritten.ToString("0.0", Fr)} To", () => null),
                });
            }
            if (s.Attributes.Count > 0)
            {
                html.Table(new[] { "N°", "Attribut", "Valeur", "Pire", "Seuil", "Brut" },
                    s.Attributes.Select(a => ((IReadOnlyList<string>)new[]
                    {
                        a.Id.ToString(CultureInfo.InvariantCulture), a.FrenchName, a.Value.ToString(CultureInfo.InvariantCulture),
                        a.Worst.ToString(CultureInfo.InvariantCulture), a.Threshold.ToString(CultureInfo.InvariantCulture), a.RawText,
                    }, AttributeStatus(a))));
            }
        }
    }

    private static CheckStatus? AttributeStatus(SmartAttribute a)
    {
        if (a.BelowThreshold) return CheckStatus.Probleme;
        if (a.Id is 5 or 197 or 198 && a.Raw > 0) return CheckStatus.Attention;
        return null;
    }

    public static CheckStatus ToStatus(DiskHealth h) => h switch
    {
        DiskHealth.Bon => CheckStatus.Ok,
        DiskHealth.Prudence => CheckStatus.Attention,
        DiskHealth.Mauvais => CheckStatus.Probleme,
        _ => CheckStatus.Info,
    };

    // --- Analyse de surface ---------------------------------------------------

    /// <summary>Fabrique du lecteur de disque (remplacée dans les tests).</summary>
    public static Func<int, long, IBlockReader> OpenDisk { get; set; } = (n, len) => new PhysicalDiskReader(PhysicalDiskReader.PathFor(n), len);

    public static async Task<ActionResult> RunSurface(ActionContext ctx, ScanMode mode)
    {
        if (ctx.Inputs.DiskNumber is not int n || n < 0) return ActionResult.Failed("Aucun disque sélectionné.");
        ctx.Step("Lecture de la liste des disques");
        var disks = await RecoveryActions.ReadDisks(ctx).ConfigureAwait(false);
        var disk = disks.FirstOrDefault(d => d.Number == n);
        if (disk is null) return ActionResult.Failed($"Le disque {n} est introuvable.");
        long length = disk.SizeBytes > 0 ? disk.SizeBytes : (long)(disk.SizeGb * 1e9);
        if (length < SurfaceScanner.BlockSize) return ActionResult.Failed($"Taille du disque {n} inconnue : analyse impossible.");

        ctx.Step($"{(mode == ScanMode.Rapide ? "Analyse rapide" : "Analyse complète")} du {disk.Describe()} (lecture seule)", 0);
        ScanResult result;
        try
        {
            using var reader = OpenDisk(n, length);
            var progress = new Progress<ScanProgress>(p =>
                ctx.Progress?.Report(new ProgressInfo($"Lecture du disque {n} · {p.BytesRead / 1e9:0.0} Go · {p.Errors} erreur(s) · {p.CurrentMBps:0} Mo/s", p.Percent)));
            result = await Task.Run(() => SurfaceScanner.Run(reader, mode, progress, ctx.Token)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ActionResult.Failed($"Impossible d'ouvrir le disque {n} en lecture : {ex.Message}");
        }

        foreach (var off in result.ErrorOffsets.Take(20))
            ctx.Warn($"Zone illisible à {off / 1e9:0.000} Go (secteur {off / 512:N0}).");
        if (result.ErrorOffsets.Count > 20) ctx.Warn($"… et {result.ErrorOffsets.Count - 20} autre(s) zone(s) illisible(s).");

        string? path = null;
        try
        {
            var now = ctx.Now();
            List<DiskHealthEntry> smart = new();
            try { smart = (await ReadHealth(ctx, disks).ConfigureAwait(false)).Where(e => e.Disk?.Number == n).ToList(); }
            catch (OperationCanceledException) { }
            var html = new HtmlReport(mode == ScanMode.Rapide ? "Analyse de surface rapide" : "Analyse de surface complète", $"{disk.Describe()} · {ctx.MachineName} · technicien : {ctx.Technician}", ctx.Settings.Brand.Company);
            html.Checks(new[] { new CheckItem("Surface", $"Résultat : {SmartEvaluator.Label(result.Verdict)}", ToStatus(result.Verdict), result.Summary) });
            html.KeyValues(new (string, string?)[]
            {
                ("Données lues", $"{result.BytesRead / 1e9:0.0} Go sur {length / 1e9:0.0} Go ({result.CoveragePercent:0.#} %)"),
                ("Blocs lus", $"{result.BlocksRead:N0} de 1 Mo"),
                ("Zones illisibles", result.Errors.ToString("N0", Fr)),
                ("Zones lentes (> 200 ms)", result.SlowBlocks.ToString("N0", Fr)),
                ("Zones très lentes (> 1 s)", result.VerySlowBlocks.ToString("N0", Fr)),
                ("Temps de lecture maximal", $"{result.MaxLatencyMs:0} ms"),
                ("Débit moyen", $"{result.AverageMBps:0} Mo/s"),
                ("Durée", result.Duration.ToString(@"hh\:mm\:ss")),
            });
            html.Table(new[] { "Temps de lecture d'un bloc", "Nombre de blocs" }, new (IReadOnlyList<string>, CheckStatus?)[]
            {
                (new[] { "moins de 10 ms", result.LatencyBuckets[0].ToString("N0", Fr) }, null),
                (new[] { "10 à 50 ms", result.LatencyBuckets[1].ToString("N0", Fr) }, null),
                (new[] { "50 à 200 ms", result.LatencyBuckets[2].ToString("N0", Fr) }, null),
                (new[] { "200 ms à 1 s", result.LatencyBuckets[3].ToString("N0", Fr) }, result.LatencyBuckets[3] > 0 ? CheckStatus.Attention : null),
                (new[] { "plus d'1 s", result.LatencyBuckets[4].ToString("N0", Fr) }, result.LatencyBuckets[4] > 0 ? CheckStatus.Probleme : null),
            });
            if (result.ErrorOffsets.Count > 0)
                html.Table(new[] { "Zone illisible (position)", "Secteur" }, result.ErrorOffsets.Take(200).Select(o => ((IReadOnlyList<string>)new[] { $"{o / 1e9:0.000} Go", (o / 512).ToString("N0", Fr) }, (CheckStatus?)CheckStatus.Probleme)));
            html.SurfaceMap(result.Zones);
            if (smart.Count > 0) AppendSmart(html, smart);
            path = html.Save(Path.Combine(ctx.Paths.ReportFolder(ctx.MachineName, now), $"Surface_disque{n}_{(mode == ScanMode.Rapide ? "rapide" : "complete")}_{now:HHmm}.html"), now);
            ctx.Info($"Rapport : {path}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ctx.Warn($"Rapport non enregistré : {ex.Message}");
        }

        var status = result.Cancelled ? ActionStatus.Annule
            : result.Verdict is DiskHealth.Mauvais or DiskHealth.Prudence ? ActionStatus.ReussiAvecAvertissements
            : ActionStatus.Reussi;
        return new ActionResult(status, result.Summary) { Data = result, OutputPath = path };
    }

    // --- Sauvetage --------------------------------------------------------------

    /// <summary>Vérifie le couple source / destination. Renvoie un message d'erreur, ou null si tout va bien.</summary>
    public static string? ValidateRescue(string? source, string? destination)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(destination)) return "Choisissez le dossier à sauver et la destination.";
        string src, dst;
        try { src = Path.GetFullPath(source); dst = Path.GetFullPath(destination); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return "Chemin invalide."; }
        if (!Directory.Exists(src)) return $"Le dossier source n'existe pas : {src}";
        var srcRoot = Path.GetPathRoot(src) ?? string.Empty;
        var dstRoot = Path.GetPathRoot(dst) ?? string.Empty;
        if (string.Equals(srcRoot, dstRoot, StringComparison.OrdinalIgnoreCase))
            return "La destination doit être sur un autre lecteur que la source (ne jamais écrire sur le disque à sauver).";
        return null;
    }

    public static string RescueTarget(string source, string destination, DateTime now)
    {
        var full = Path.GetFullPath(source).TrimEnd('\\', '/');
        var name = Path.GetFileName(full);
        if (string.IsNullOrEmpty(name)) name = "Lecteur_" + full.TrimEnd(':');
        return Path.Combine(destination, $"Sauvetage_{FileLogSink.SafeName(name)}_{now:yyyy-MM-dd_HHmm}");
    }

    public static IReadOnlyList<string> RobocopyArgs(string source, string target, string logFile) => new[]
    {
        source.TrimEnd('\\').Length == 2 ? source.TrimEnd('\\') + "\\" : source.TrimEnd('\\'),
        target,
        "/E", "/COPY:DAT", "/DCOPY:T", "/R:1", "/W:1", "/XJ", "/B", "/NP", "/NDL", "/NFL", "/TEE",
        "/XD", "$RECYCLE.BIN", "System Volume Information",
        "/UNILOG:" + logFile,
    };

    public static async Task<ActionResult> RunRescue(ActionContext ctx)
    {
        var error = ValidateRescue(ctx.Inputs.SourceFolder, ctx.Inputs.DestinationFolder);
        if (error is not null) return ActionResult.Failed(error);
        var now = ctx.Now();
        var target = RescueTarget(ctx.Inputs.SourceFolder!, ctx.Inputs.DestinationFolder!, now);
        var log = Path.Combine(ctx.Paths.ReportFolder(ctx.MachineName, now), $"Sauvetage_{now:HHmm}.log");
        ctx.Step($"Copie de {ctx.Inputs.SourceFolder} vers {target}");
        var o = await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("robocopy.exe"), RobocopyArgs(ctx.Inputs.SourceFolder!, target, log))
        {
            Timeout = TimeSpan.FromHours(48),
        }).ConfigureAwait(false);
        if (o.Simulated) return ActionResult.Ok("Sauvetage : simulé.");
        if (o.TimedOut) return ActionResult.Failed("Sauvetage interrompu (délai dépassé).");
        var result = ExitCodes.Robocopy(o.ExitCode) switch
        {
            RobocopyOutcome.Success => ActionResult.Ok($"Données copiées dans {target}."),
            RobocopyOutcome.NothingToCopy => ActionResult.Warning("Aucun fichier à copier."),
            RobocopyOutcome.Partial => ActionResult.Warning($"Copie terminée avec des fichiers illisibles ou refusés (voir {Path.GetFileName(log)}). Les fichiers lisibles sont dans {target}."),
            _ => ActionResult.Failed($"Échec de la copie (code {o.ExitCode}). Voir le journal {Path.GetFileName(log)}."),
        };
        return result with { OutputPath = Directory.Exists(target) ? target : null };
    }
}
