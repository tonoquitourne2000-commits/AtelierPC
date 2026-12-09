using AtelierPC.Core.Bench;
using AtelierPC.Core.Config;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Logging;

namespace AtelierPC.Core.Diagnostics;

/// <summary>Note d'une catégorie (Performances, Stockage…).</summary>
public sealed class ScoreCategory
{
    public string Name { get; set; } = string.Empty;
    public double Points { get; set; }
    /// <summary>Barème de la catégorie ; 0 = non évaluée (ex. pas de batterie).</summary>
    public double Max { get; set; }
    public List<string> Details { get; set; } = new();
    public int Percent => Max > 0 ? (int)Math.Round(Points * 100 / Max) : 0;
}

/// <summary>Note globale du PC sur 100, conservée dans Etat\&lt;PC&gt;_note.json.</summary>
public sealed class PcScoreResult
{
    public DateTime Date { get; set; }
    public string MachineName { get; set; } = string.Empty;
    public int Total { get; set; }
    public string Grade { get; set; } = string.Empty;
    public string Comment { get; set; } = string.Empty;
    public List<ScoreCategory> Categories { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
    /// <summary>Vrai si les tests de performance ont été pris en compte (sinon estimation d'après le matériel).</summary>
    public bool UsedBenchmarks { get; set; }
}

/// <summary>
/// Calcul de la note : Performances 30, Stockage 20, Windows 20, Sécurité 15, Batterie et températures 15.
/// Une catégorie sans mesure possible (ex. PC fixe sans batterie) est retirée et la note ramenée sur 100.
/// </summary>
public static class PcScoreCalculator
{
    // Références de calibrage : un PC de bureau récent de milieu de gamme.
    public const double CpuSingleReference = 1000;
    public const double CpuMultiReference = 7500;

    public static string GradeFor(int total) => total switch
    {
        >= 85 => "Excellent",
        >= 70 => "Bon",
        >= 50 => "Moyen",
        _ => "À revoir",
    };

    public static string CommentFor(int total) => total switch
    {
        >= 85 => "PC en très bon état, rien d'urgent à prévoir.",
        >= 70 => "PC en bon état ; quelques améliorations possibles.",
        >= 50 => "PC utilisable mais plusieurs points méritent une intervention.",
        _ => "PC en mauvais état : intervention recommandée avant de le rendre au client.",
    };

    public static PcScoreResult Compute(DiagnosticData d, IReadOnlyList<DiskHealthLine> disks, BenchResults? bench, double? cpuTempC, DateTime now, string machine)
    {
        var recs = new List<string>();
        var perf = Performance(d, disks, bench, recs);
        var storage = Storage(d, disks, recs);
        var windows = Windows(d, now, recs);
        var security = Security(d, recs);
        var battery = BatteryThermal(d, cpuTempC, bench?.Gpu?.MaxTemperatureC, recs);

        var cats = new List<ScoreCategory> { perf, storage, windows, security, battery };
        double max = cats.Sum(c => c.Max);
        double pts = cats.Sum(c => c.Points);
        int total = max > 0 ? (int)Math.Round(pts * 100 / max) : 0;

        // Un disque en mauvais état plafonne la note : le PC n'est pas fiable.
        if (disks.Any(x => x.Health == DiskHealth.Mauvais) && total > 45)
        {
            total = 45;
            recs.Insert(0, "Note plafonnée à 45 : un disque est en mauvais état.");
        }

        return new PcScoreResult
        {
            Date = now,
            MachineName = machine,
            Total = total,
            Grade = GradeFor(total),
            Comment = CommentFor(total),
            Categories = cats,
            Recommendations = recs.Distinct().ToList(),
            UsedBenchmarks = bench?.Cpu is not null || bench?.Disk is not null,
        };
    }

    private static ScoreCategory Performance(DiagnosticData d, IReadOnlyList<DiskHealthLine> disks, BenchResults? bench, List<string> recs)
    {
        var c = new ScoreCategory { Name = "Performances", Max = 30 };

        // Processeur : 12 points
        if (bench?.Cpu is { } cpu)
        {
            double ratio = 0.4 * Math.Min(1.2, cpu.SingleThread / CpuSingleReference) + 0.6 * Math.Min(1.2, cpu.MultiThread / CpuMultiReference);
            double p = Math.Clamp(ratio, 0, 1) * 12;
            c.Points += p;
            c.Details.Add($"Processeur (test) : {cpu.SingleThread:0} pts sur un cœur, {cpu.MultiThread:0} pts sur {cpu.Threads} threads → {p:0.#}/12");
        }
        else if (d.CpuThreads is int t)
        {
            double p = t >= 12 ? 11 : t >= 8 ? 9 : t >= 4 ? 6 : t >= 2 ? 3 : 1;
            c.Points += p;
            c.Details.Add($"Processeur (estimation, {t} threads) → {p}/12 · lancez le test processeur pour une mesure réelle");
        }
        else c.Max -= 12;

        // Mémoire : 8 points
        if (d.RamGb is double ram)
        {
            double p = ram >= 15 ? 8 : ram >= 7.5 ? 6 : ram >= 3.5 ? 3 : 0;
            c.Points += p;
            c.Details.Add($"Mémoire : {ram:0.#} Go → {p}/8");
            if (ram < 7.5) recs.Add($"Ajouter de la mémoire : {ram:0.#} Go est juste pour Windows {(d.IsWindows11 == true ? "11" : "10")} (8 Go minimum conseillés, 16 Go confortables).");
        }
        else c.Max -= 8;

        // Disque système : 10 points
        var sys = disks.FirstOrDefault(x => x.IsSystem);
        if (bench?.Disk is { } db)
        {
            double p = db.SeqReadMBps >= 2000 ? 10 : db.SeqReadMBps >= 450 ? 8 : db.SeqReadMBps >= 250 ? 5 : 2;
            if (db.Random4kReadIops < 2000) p = Math.Min(p, 3);
            c.Points += p;
            c.Details.Add($"Disque système (test) : lecture {db.SeqReadMBps:0} Mo/s, {db.Random4kReadIops:0} IOPS en 4 Ko → {p}/10");
            if (p <= 3) recs.Add("Remplacer le disque dur système par un SSD : c'est l'amélioration la plus visible pour le client.");
        }
        else if (sys is not null)
        {
            double p = sys.IsNvme ? 10 : sys.IsSsd ? 8 : 2;
            c.Points += p;
            c.Details.Add($"Disque système : {sys.Media} → {p}/10");
            if (!sys.IsSsd) recs.Add("Remplacer le disque dur système par un SSD : c'est l'amélioration la plus visible pour le client.");
        }
        else c.Max -= 10;

        return c;
    }

    private static ScoreCategory Storage(DiagnosticData d, IReadOnlyList<DiskHealthLine> disks, List<string> recs)
    {
        var c = new ScoreCategory { Name = "Stockage", Max = 20 };

        // Santé des disques : 12 points (le pire disque compte)
        if (disks.Count > 0)
        {
            var worst = disks.Max(x => x.Health);
            double p = worst switch { DiskHealth.Bon => 12, DiskHealth.Prudence => 5, DiskHealth.Mauvais => 0, _ => 8 };
            c.Points += p;
            foreach (var x in disks)
                c.Details.Add($"{x.Model} : {SmartEvaluator.Label(x.Health)}{(x.LifePercent is int l ? $", durée de vie {l} %" : "")}");
            if (worst == DiskHealth.Mauvais) recs.Add("Sauvegarder les données et remplacer le disque en mauvais état.");
            else if (worst == DiskHealth.Prudence) recs.Add("Sauvegarder les données : un disque montre des signes d'usure (voir Récupération › Santé SMART).");
        }
        else
        {
            c.Max -= 12;
            c.Details.Add("Santé SMART non lue (outil absent ou disques non compatibles).");
        }

        // Espace libre du lecteur système : 8 points
        if (d.SystemVolume is { } v && v.SizeGb > 0)
        {
            double p = v.FreePercent >= 20 && v.FreeGb >= 30 ? 8 : v.FreePercent >= 10 && v.FreeGb >= 15 ? 4 : 0;
            c.Points += p;
            c.Details.Add($"Espace libre sur {v.Letter} : {v.FreeGb:0} Go ({v.FreePercent} %) → {p}/8");
            if (p < 8) recs.Add($"Libérer de l'espace sur {v.Letter} (Maintenance › Nettoyer Windows) : {v.FreeGb:0} Go libres seulement.");
        }
        else c.Max -= 8;

        if (d.DiskErrors30d is > 0)
        {
            c.Points = Math.Max(0, c.Points - 3);
            c.Details.Add($"{d.DiskErrors30d} erreur(s) disque dans les journaux sur 30 jours (−3)");
            recs.Add("Erreurs disque dans les journaux de Windows : vérifier la surface du disque (Récupération › Analyse de surface).");
        }
        return c;
    }

    private static ScoreCategory Windows(DiagnosticData d, DateTime now, List<string> recs)
    {
        var c = new ScoreCategory { Name = "Windows", Max = 20 };

        if (d.Activated is bool act)
        {
            c.Points += act ? 5 : 0;
            c.Details.Add(act ? "Windows activé → 5/5" : "Windows NON activé → 0/5");
            if (!act) recs.Add("Activer Windows (licence absente ou non reconnue).");
        }
        else c.Max -= 5;

        if (d.IsWindows11 is bool w11)
        {
            double p = w11 ? 5 : 1;
            c.Points += p;
            c.Details.Add(w11 ? $"Windows 11 {d.OsDisplayVersion} → 5/5" : $"Windows 10 {d.OsDisplayVersion} : support terminé depuis octobre 2025 → 1/5");
            if (!w11) recs.Add("Passer à Windows 11 si le PC est compatible (Préparation › Mettre à niveau Windows), sinon informer le client de la fin du support de Windows 10.");
        }
        else c.Max -= 5;

        if (d.DaysSinceLastUpdate(now) is int days)
        {
            double p = days <= 45 ? 5 : days <= 90 ? 3 : 0;
            c.Points += p;
            c.Details.Add($"Dernière mise à jour il y a {days} jour(s) → {p}/5");
            if (p < 5) recs.Add("Lancer Windows Update (Préparation).");
        }
        else c.Max -= 5;

        // Stabilité : 5 points
        double stab = 5;
        var notes = new List<string>();
        if (d.Crashes30d is > 0) { stab -= Math.Min(3, d.Crashes30d.Value); notes.Add($"{d.Crashes30d} écran(s) bleu(s)"); }
        if (d.DevicesInError.Count > 0) { stab -= 1; notes.Add($"{d.DevicesInError.Count} périphérique(s) en erreur"); }
        if (d.WheaErrors30d is > 0) { stab -= 1; notes.Add($"{d.WheaErrors30d} erreur(s) matérielle(s) WHEA"); }
        if (d.UnexpectedShutdowns30d is > 2) { stab -= 1; notes.Add($"{d.UnexpectedShutdowns30d} arrêts brutaux"); }
        stab = Math.Max(0, stab);
        c.Points += stab;
        c.Details.Add(notes.Count == 0 ? "Stabilité : aucun incident sur 30 jours → 5/5" : $"Stabilité sur 30 jours : {string.Join(", ", notes)} → {stab}/5");
        if (d.Crashes30d is > 0) recs.Add("Écrans bleus récents : vérifier la mémoire (Diagnostic de la mémoire Windows), les pilotes et les températures.");
        if (d.DevicesInError.Count > 0) recs.Add("Installer ou réparer les pilotes des périphériques en erreur.");
        if (d.PendingReboot == true) recs.Add("Redémarrer le PC : une mise à jour attend un redémarrage.");
        if (d.StartupCount is > 15) recs.Add($"{d.StartupCount} programmes se lancent au démarrage : en désactiver (Maintenance › Programmes au démarrage).");
        return c;
    }

    private static ScoreCategory Security(DiagnosticData d, List<string> recs)
    {
        var c = new ScoreCategory { Name = "Sécurité", Max = 15 };

        bool av = d.HasActiveAntivirus;
        c.Points += av ? 5 : 0;
        c.Details.Add(av ? "Antivirus actif → 5/5" : "Aucun antivirus actif → 0/5");
        if (!av) recs.Add("Réactiver la protection en temps réel de Microsoft Defender ou de l'antivirus installé.");

        if (d.DefenderRealtime == true && d.DefenderSignatureAgeDays is int age)
        {
            double p = age <= 7 ? 2 : 0;
            c.Points += p;
            c.Details.Add($"Définitions antivirus : {age} jour(s) → {p}/2");
            if (p == 0) recs.Add("Mettre à jour Microsoft Defender (Préparation).");
        }
        else if (av) c.Points += 2; // antivirus tiers actif : définitions non lisibles, on fait confiance
        else c.Details.Add("Définitions antivirus → 0/2");

        if (d.FirewallOff is { } off)
        {
            double p = off.Count == 0 ? 3 : 0;
            c.Points += p;
            c.Details.Add(off.Count == 0 ? "Pare-feu actif sur tous les profils → 3/3" : $"Pare-feu désactivé ({string.Join(", ", off)}) → 0/3");
            if (off.Count > 0) recs.Add("Réactiver le pare-feu Windows.");
        }
        else c.Max -= 3;

        if (d.UacEnabled is bool uac)
        {
            c.Points += uac ? 2 : 0;
            c.Details.Add(uac ? "Contrôle de compte d'utilisateur actif → 2/2" : "Contrôle de compte d'utilisateur DÉSACTIVÉ → 0/2");
            if (!uac) recs.Add("Réactiver le contrôle de compte d'utilisateur (UAC).");
        }
        else c.Max -= 2;

        if (d.SecureBoot is bool sb)
        {
            c.Points += sb ? 2 : 0;
            c.Details.Add(sb ? "Démarrage sécurisé actif → 2/2" : "Démarrage sécurisé inactif → 0/2");
        }
        else c.Max -= 2;

        if (d.TpmPresent is bool tpm)
        {
            bool v2 = tpm && (d.TpmVersion ?? string.Empty).StartsWith('2');
            c.Points += v2 ? 1 : 0;
            c.Details.Add(v2 ? "Puce TPM 2.0 → 1/1" : tpm ? $"Puce TPM {d.TpmVersion} (2.0 attendu) → 0/1" : "Pas de puce TPM active → 0/1");
        }
        else c.Max -= 1;
        return c;
    }

    private static ScoreCategory BatteryThermal(DiagnosticData d, double? cpuTempC, double? gpuMaxTempC, List<string> recs)
    {
        var c = new ScoreCategory { Name = "Batterie et températures", Max = 15 };

        if (d.BatteryHealthPercent is int bh)
        {
            double p = bh >= 80 ? 10 : bh >= 60 ? 6 : bh >= 40 ? 3 : 0;
            c.Points += p;
            c.Details.Add($"Batterie : {bh} % de sa capacité d'origine{(d.BatteryCycles is > 0 ? $", {d.BatteryCycles} cycles" : "")} → {p}/10");
            if (bh < 60) recs.Add($"Proposer le remplacement de la batterie ({bh} % de sa capacité d'origine).");
        }
        else
        {
            c.Max -= 10;
            c.Details.Add(d.BatteryPresent == true ? "Batterie : capacité non communiquée par le fabricant." : "Pas de batterie (PC fixe).");
        }

        if (cpuTempC is double t && t > 0)
        {
            double p = t < 80 ? 5 : t < 90 ? 3 : 0;
            c.Points += p;
            c.Details.Add($"Température processeur relevée : {t:0} °C → {p}/5");
            if (p < 5) recs.Add("Températures élevées : dépoussiérer, vérifier les ventilateurs et changer la pâte thermique.");
        }
        else
        {
            c.Max -= 5;
            c.Details.Add("Température processeur non lue (ouvrir la page Matériel et capteurs avant le diagnostic).");
        }

        if (gpuMaxTempC is double g && g > 0)
        {
            if (g >= 90)
            {
                c.Points = Math.Max(0, c.Points - 2);
                c.Details.Add($"Carte graphique : {g:0} °C au test de charge (−2)");
                recs.Add("La carte graphique chauffe beaucoup en charge : nettoyer ses ventilateurs et radiateurs.");
            }
            else c.Details.Add($"Carte graphique : {g:0} °C au maximum pendant le test de charge");
        }
        return c;
    }
}

/// <summary>Dernière note de chaque PC (Etat\&lt;PC&gt;_note.json).</summary>
public sealed class ScoreStore
{
    private readonly KitPaths _paths;
    public ScoreStore(KitPaths paths) => _paths = paths;

    public string FileFor(string machine) => Path.Combine(_paths.StateDir, $"{FileLogSink.SafeName(machine)}_note.json");

    public PcScoreResult? Load(string machine)
    {
        var f = FileFor(machine);
        if (!File.Exists(f)) return null;
        var r = JsonStore.Load<PcScoreResult>(f, () => null!);
        return r.Error is null ? r.Value : null;
    }

    public void Save(PcScoreResult s) => JsonStore.Save(FileFor(s.MachineName), s);
}
