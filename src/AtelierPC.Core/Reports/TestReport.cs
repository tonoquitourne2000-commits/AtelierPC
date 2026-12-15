using System.Globalization;
using System.Text.Json;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Config;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Info;

namespace AtelierPC.Core.Reports;

/// <summary>Étendue d'un rapport de tests : complet, ou un seul composant.</summary>
public enum ReportScope { Complet, Processeur, CarteGraphique, Memoire, Stockage }

/// <summary>Ligne de tableau d'un rapport, avec un état facultatif (couleur et pastille).</summary>
public sealed record ReportRow(IReadOnlyList<string> Cells, CheckStatus? Status = null);

/// <summary>Bloc d'un rapport : faits clés, tableau facultatif et remarque.</summary>
public sealed record ReportSection(string Title, CheckStatus Status, string Verdict)
{
    public List<(string Key, string Value)> Facts { get; init; } = new();
    public IReadOnlyList<string>? Headers { get; init; }
    public List<ReportRow> Rows { get; init; } = new();
    public string? Note { get; init; }
}

/// <summary>Données d'entrée d'un rapport (lues sur la clé : résultats enregistrés, dernier relevé SMART…).</summary>
public sealed record ReportInputs
{
    public required string Machine { get; init; }
    public string Technician { get; init; } = string.Empty;
    public string Client { get; init; } = string.Empty;
    public string Folder { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
    public SystemSnapshot? System { get; init; }
    public BenchResults Bench { get; init; } = new();
    public DiskHealthSummary? Smart { get; init; }
    public IReadOnlyList<SessionLine> Operations { get; init; } = Array.Empty<SessionLine>();
    public BrandSettings Brand { get; init; } = new();
    public bool Simulation { get; init; }
    public DateTime Now { get; init; } = DateTime.Now;
}

/// <summary>
/// Rapport de tests (complet ou par composant), construit une fois puis rendu en HTML (ici) et en PDF (interface).
/// N'invente rien : un test qui n'a pas été fait apparaît « Non testé ».
/// </summary>
public sealed record TestReport
{
    public required ReportScope Scope { get; init; }
    public required string Title { get; init; }
    public required string Subtitle { get; init; }
    public required string Company { get; init; }
    public string BrandLines { get; init; } = string.Empty;
    public required DateTime Generated { get; init; }
    public bool Simulation { get; init; }
    public CheckStatus Status { get; init; }
    public string Verdict { get; init; } = string.Empty;
    public List<(string Key, string Value)> Identity { get; init; } = new();
    public List<ReportSection> Sections { get; init; } = new();
    public List<CheckItem> Anomalies { get; init; } = new();
    public List<SessionLine> Operations { get; init; } = new();
    public string Notes { get; init; } = string.Empty;

    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    public static string ScopeLabel(ReportScope s) => s switch
    {
        ReportScope.Processeur => "Processeur",
        ReportScope.CarteGraphique => "Carte graphique",
        ReportScope.Memoire => "Mémoire vive",
        ReportScope.Stockage => "Stockage",
        _ => "Complet",
    };

    /// <summary>Nom de fichier sans extension, par exemple « Rapport_memoire_143012 ».</summary>
    public string FileStem => $"Rapport_{Scope switch
    {
        ReportScope.Processeur => "processeur",
        ReportScope.CarteGraphique => "carte_graphique",
        ReportScope.Memoire => "memoire",
        ReportScope.Stockage => "stockage",
        _ => "complet",
    }}_{Generated:HHmmss}";

    // --- Construction ------------------------------------------------------------------

    public static TestReport Build(ReportScope scope, ReportInputs i)
    {
        var sections = new List<ReportSection>();
        if (scope is ReportScope.Complet or ReportScope.Processeur) sections.Add(Processor(i));
        if (scope is ReportScope.Complet or ReportScope.CarteGraphique) sections.Add(Graphics(i));
        if (scope is ReportScope.Complet or ReportScope.Memoire) sections.Add(Memory(i));
        if (scope is ReportScope.Complet or ReportScope.Stockage) sections.Add(Storage(i));

        var anomalies = sections.Where(s => s.Status is CheckStatus.Attention or CheckStatus.Probleme)
            .Select(s => new CheckItem(s.Title, s.Verdict, s.Status,
                string.Join("\n", s.Rows.Where(r => r.Status is CheckStatus.Attention or CheckStatus.Probleme).Select(r => $"{r.Cells[1]} : {r.Cells[2]}"))))
            .ToList();
        if (scope == ReportScope.Complet && i.System is { } sys)
        {
            if (sys.SystemDriveFreePercent is double free && free < 10)
                anomalies.Add(new CheckItem("Système", "Espace disque faible", CheckStatus.Attention, $"{free:0} % libres sur le disque système.", "Libérer de l'espace (nettoyage, déplacement de fichiers)."));
            if (sys.DaysSinceLastUpdate(i.Now) is int days && days > 60)
                anomalies.Add(new CheckItem("Système", "Mises à jour en retard", CheckStatus.Attention, $"Dernière mise à jour il y a {days} jours.", "Lancer Windows Update."));
            if (sys.OsActivated == false)
                anomalies.Add(new CheckItem("Système", "Windows non activé", CheckStatus.Attention, "La licence Windows n'est pas activée."));
            if (sys.DefenderRealtime == false)
                anomalies.Add(new CheckItem("Système", "Protection en temps réel désactivée", CheckStatus.Attention, "Microsoft Defender ne protège pas le poste en temps réel (ou un autre antivirus le remplace)."));
        }

        var tested = sections.Where(s => s.Status != CheckStatus.Info).ToList();
        var worst = tested.Count == 0 ? CheckStatus.Info : tested.Max(s => s.Status);
        if (anomalies.Count > 0 && worst < CheckStatus.Attention) worst = CheckStatus.Attention;
        string verdict = worst switch
        {
            CheckStatus.Probleme => "Problème détecté : voir les anomalies.",
            CheckStatus.Attention => "Points à surveiller : voir les anomalies.",
            CheckStatus.Ok when sections.Any(s => s.Status == CheckStatus.Info) => "Aucune anomalie dans les tests réalisés ; certains tests n'ont pas été faits.",
            CheckStatus.Ok => "Aucune anomalie détectée dans les tests réalisés.",
            _ => "Aucun test enregistré pour ce poste : lancer les tests depuis la page Tests.",
        };

        var identity = new List<(string, string)>
        {
            ("Poste", i.Machine),
            ("Fabricant et modèle", Join(i.System?.Manufacturer, i.System?.Model)),
            ("Numéro de série", V(i.System?.SerialNumber)),
            ("Windows", Join(i.System?.OsCaption, i.System?.OsDisplayVersion, i.System?.OsBuild is { } b ? $"build {b}" : null)),
            ("Processeur", i.System?.CpuName is { } cpu ? $"{cpu}{(i.System.CpuCores is int c ? $" · {c} cœurs" : "")}{(i.System.CpuThreads is int t ? $" / {t} threads" : "")}" : "Non disponible"),
            ("Mémoire vive", i.System?.RamGb is double ram ? $"{ram.ToString("0.#", Fr)} Go" : "Non disponible"),
            ("Disque système", Join(i.System?.SystemDiskModel, i.System?.SystemDiskMedia)),
        };
        if (!string.IsNullOrWhiteSpace(i.Client)) identity.Insert(0, ("Client", i.Client));
        if (!string.IsNullOrWhiteSpace(i.Folder)) identity.Insert(0, ("Dossier", i.Folder));
        identity.Add(("Technicien", V(i.Technician)));

        return new TestReport
        {
            Scope = scope,
            Title = scope == ReportScope.Complet ? "Rapport complet des tests" : $"Rapport de test · {ScopeLabel(scope)}",
            Subtitle = $"{i.Machine} · {i.Now.ToString("dddd d MMMM yyyy 'à' HH:mm", Fr)}",
            Company = string.IsNullOrWhiteSpace(i.Brand.Company) ? i.Brand.AppName : i.Brand.Company,
            BrandLines = string.Join("\n", new[] { i.Brand.Tagline, i.Brand.Contact }.Where(s => !string.IsNullOrWhiteSpace(s))),
            Generated = i.Now,
            Simulation = i.Simulation,
            Status = worst,
            Verdict = verdict,
            Identity = identity,
            Sections = sections,
            Anomalies = anomalies,
            Operations = scope == ReportScope.Complet ? i.Operations.ToList() : new(),
            Notes = i.Notes,
        };
    }

    private static ReportSection Processor(ReportInputs i)
    {
        var b = i.Bench;
        var rows = new List<ReportRow>();
        if (b.Cpu is { } c)
            rows.Add(new([Date(c.Date), "Performance", $"1 cœur : {Num(c.SingleThread)} pts · tous les cœurs : {Num(c.MultiThread)} pts ({c.Threads} threads)", "—", "Mesuré"], CheckStatus.Ok));
        if (b.CpuStability is { } s) rows.Add(StabilityRow("Stabilité (calculs vérifiés)", s));
        return Component("Processeur", rows, b.CpuStability,
            "Performance mesurée par un calcul de référence ; la stabilité vérifie chaque résultat de calcul sous charge, avec surveillance de la température.",
            b.Cpu is null && b.CpuStability is null);
    }

    private static ReportSection Graphics(ReportInputs i)
    {
        var b = i.Bench;
        var rows = new List<ReportRow>();
        if (b.Gpu is { } g)
        {
            var hot = g.MaxTemperatureC is >= 85;
            rows.Add(new([Date(g.Date), "Performance", $"{g.Adapter} · {Num(g.Gflops)} GFLOPS", Temp(g.MaxTemperatureC), hot ? "Température élevée" : "Mesuré"], hot ? CheckStatus.Attention : CheckStatus.Ok));
        }
        if (b.GpuStability is { } s) rows.Add(StabilityRow("Stabilité (calculs vérifiés)", s));
        return Component("Carte graphique", rows, b.GpuStability,
            "La stabilité compare chaque résultat calculé par la carte à la valeur attendue et surveille les réinitialisations du pilote.",
            b.Gpu is null && b.GpuStability is null);
    }

    private static ReportSection Memory(ReportInputs i)
    {
        var b = i.Bench;
        var rows = new List<ReportRow>();
        if (b.Ram is { } r)
            rows.Add(new([Date(r.Date), "Débit (pas une recherche d'erreurs)", $"Copie : {r.CopyGBps.ToString("0.0", Fr)} Go/s · latence : {r.LatencyNs.ToString("0", Fr)} ns", "—", "Mesuré"], CheckStatus.Ok));
        if (b.RamStability is { } s) rows.Add(StabilityRow("Recherche d'erreurs (motifs vérifiés)", s));
        var note = "Le débit mesure la vitesse ; seule la recherche d'erreurs vérifie que la mémoire restitue exactement ce qui y a été écrit.";
        if (b.Ram is not null && b.RamStability is null) note += " Aucune recherche d'erreurs n'a été faite.";
        return Component("Mémoire vive", rows, b.RamStability, note, b.Ram is null && b.RamStability is null);
    }

    private static ReportSection Storage(ReportInputs i)
    {
        var rows = new List<ReportRow>();
        var status = CheckStatus.Info;
        if (i.Smart is { } smart)
        {
            foreach (var d in smart.Disks)
            {
                var st = d.Health switch { DiskHealth.Bon => CheckStatus.Ok, DiskHealth.Prudence => CheckStatus.Attention, DiskHealth.Mauvais => CheckStatus.Probleme, _ => CheckStatus.Info };
                var detail = string.Join(" · ", new[]
                {
                    d.Media,
                    d.LifePercent is int life ? $"durée de vie restante estimée {life} %" : null,
                    d.Reasons.Count > 0 ? string.Join(" ; ", d.Reasons) : null,
                }.Where(x => !string.IsNullOrWhiteSpace(x)));
                rows.Add(new([Date(smart.Date), $"SMART · {(d.Number is int n ? $"disque {n} · " : "")}{d.Model}{(d.IsSystem ? " (système)" : "")}", detail, d.TemperatureC is int t ? $"{t} °C" : "—", Health(d.Health)], st));
                status = Worse(status, st);
            }
            if (smart.Disks.Count == 0) rows.Add(new([Date(smart.Date), "SMART", "Aucun disque lisible par smartctl.", "—", "Non disponible"], CheckStatus.Info));
        }
        if (i.Bench.Disk is { } dk)
        {
            rows.Add(new([Date(dk.Date), $"Lecture / écriture · {dk.Target}",
                $"Séquentiel : lecture {Num(dk.SeqReadMBps)} Mo/s, écriture {Num(dk.SeqWriteMBps)} Mo/s · aléatoire 4 Kio : lecture {Num(dk.Random4kReadIops)} IOPS, écriture {Num(dk.Random4kWriteIops)} IOPS",
                "—", "Mesuré"], CheckStatus.Ok));
            if (status == CheckStatus.Info) status = CheckStatus.Ok;
        }
        bool none = i.Smart is null && i.Bench.Disk is null;
        var verdict = none ? "Non testé" : status switch
        {
            CheckStatus.Probleme => "Disque défaillant ou à risque",
            CheckStatus.Attention => "Disque à surveiller",
            CheckStatus.Ok => "Aucune anomalie détectée",
            _ => "Données SMART incomplètes",
        };
        return new ReportSection("Stockage", none ? CheckStatus.Info : status, verdict)
        {
            Headers = Headers,
            Rows = rows,
            Note = none
                ? "Lancer « Santé SMART » (page Récupération) et la mesure du disque (page Tests)."
                : "SMART : dernier relevé enregistré sur la clé. Les débits dépendent du disque, de son remplissage et de l'interface.",
        };
    }

    private static readonly string[] Headers = ["Date", "Test", "Résultat", "Temp. max.", "État"];

    private static ReportSection Component(string title, List<ReportRow> rows, StabilityResult? stability, string note, bool none)
    {
        if (none)
            return new ReportSection(title, CheckStatus.Info, "Non testé") { Headers = Headers, Rows = rows, Note = note };
        var status = rows.Count == 0 ? CheckStatus.Info : rows.Max(r => r.Status ?? CheckStatus.Info);
        var verdict = status switch
        {
            CheckStatus.Probleme => stability is { Errors: > 0 } ? $"{stability.Errors:N0} erreur(s) détectée(s)" : "Test en échec",
            CheckStatus.Attention => "À vérifier",
            _ => stability is null ? "Performance mesurée · stabilité non testée" : "Aucune erreur détectée",
        };
        return new ReportSection(title, status, verdict) { Headers = Headers, Rows = rows, Note = note };
    }

    private static ReportRow StabilityRow(string label, StabilityResult s)
    {
        var st = s.Status switch
        {
            "Reussi" => CheckStatus.Ok,
            "ReussiAvecAvertissements" => CheckStatus.Attention,
            "Echec" => CheckStatus.Probleme,
            _ => CheckStatus.Attention,
        };
        if (s.Errors > 0) st = CheckStatus.Probleme;
        var state = s.Errors > 0 ? $"{s.Errors:N0} erreur(s)" : st switch { CheckStatus.Ok => "Aucune erreur", CheckStatus.Probleme => "Échec", _ => "Incomplet ou arrêté" };
        var result = string.Join(" · ", new[] { $"durée {s.Minutes.ToString("0.#", Fr)} min", s.Load > 0 ? $"charge {s.Load} %" : null, s.Detail, s.Message }.Where(x => !string.IsNullOrWhiteSpace(x)));
        return new([Date(s.Date), label, result, Temp(s.MaxTemperatureC), state], st);
    }

    private static CheckStatus Worse(CheckStatus a, CheckStatus b) => (CheckStatus)Math.Max((int)a, (int)b);

    private static string Health(DiskHealth h) => h switch
    {
        DiskHealth.Bon => "Bon",
        DiskHealth.Prudence => "Prudence",
        DiskHealth.Mauvais => "Mauvais",
        _ => "Inconnu",
    };

    private static string Date(DateTime d) => d.ToString("dd/MM/yyyy HH:mm", Fr);
    private static string Num(double v) => v.ToString("N0", Fr);
    private static string Temp(double? t) => t is double v ? $"{v.ToString("0", Fr)} °C" : "Non lue";
    private static string V(string? s) => string.IsNullOrWhiteSpace(s) ? "Non disponible" : s.Trim();
    private static string Join(params string?[] parts)
    {
        var p = parts.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()).ToArray();
        return p.Length == 0 ? "Non disponible" : string.Join(" · ", p);
    }

    // --- Rendu HTML ----------------------------------------------------------------------

    public string ToHtml()
    {
        var html = new HtmlReport((Simulation ? "SIMULATION · " : "") + Title, Subtitle, Company, BrandLines);
        html.Verdict(Status, Verdict);
        html.Section("Poste").KeyValues(Identity.Select(x => (x.Key, (string?)x.Value)));
        if (Sections.Count > 1)
            html.Section("Synthèse par composant").Summary(Sections.Select(s => (s.Title, s.Verdict, s.Status)));
        html.Section("Anomalies");
        if (Anomalies.Count == 0) html.Paragraph("Aucune anomalie dans les tests réalisés.");
        else html.Checks(Anomalies);
        foreach (var s in Sections)
        {
            html.Section($"{s.Title} · {s.Verdict}");
            if (s.Rows.Count == 0) html.Paragraph("Aucun résultat enregistré.");
            else html.Table(s.Headers ?? Headers, s.Rows.Select(r => (r.Cells, r.Status)));
            if (!string.IsNullOrWhiteSpace(s.Note)) html.Paragraph(s.Note);
        }
        if (Operations.Count > 0)
            html.Section("Opérations de la session").Table(["Heure", "Opération"], Operations.Select(o => ((IReadOnlyList<string>)[o.Time, o.Text], (CheckStatus?)KindStatus(o.Kind))));
        if (!string.IsNullOrWhiteSpace(Notes)) html.Section("Observations et recommandations").Paragraph(Notes);
        return html.Build(Generated);
    }

    public static CheckStatus? KindStatus(string kind) => kind switch
    {
        "ok" => CheckStatus.Ok,
        "warn" => CheckStatus.Attention,
        "error" => CheckStatus.Probleme,
        _ => null,
    };

    public string ToJson() => JsonSerializer.Serialize(new
    {
        Scope = Scope.ToString(), Title, Generated, Simulation, Status = Status.ToString(), Verdict,
        Identity = Identity.Select(x => new { x.Key, x.Value }),
        Sections = Sections.Select(s => new { s.Title, Status = s.Status.ToString(), s.Verdict, Rows = s.Rows.Select(r => new { r.Cells, Status = r.Status?.ToString() }), s.Note }),
        Anomalies = Anomalies.Select(a => new { a.Category, a.Title, Status = a.Status.ToString(), a.Detail, a.Advice }),
    }, new JsonSerializerOptions { WriteIndented = true });
}
