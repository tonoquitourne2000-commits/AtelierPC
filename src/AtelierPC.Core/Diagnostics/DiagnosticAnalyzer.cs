using System.Globalization;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Reports;

namespace AtelierPC.Core.Diagnostics;

/// <summary>Transforme les données relevées en points de contrôle lisibles, avec un conseil pour chaque problème.</summary>
public static class DiagnosticAnalyzer
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    public static List<CheckItem> Analyze(DiagnosticData d, IReadOnlyList<DiskHealthLine> disks, BenchResults? bench, double? cpuTempC, double? gpuTempC, DateTime now)
    {
        var list = new List<CheckItem>();
        void Add(string cat, string title, CheckStatus s, string detail, string? advice = null) => list.Add(new CheckItem(cat, title, s, detail, advice));

        // --- Windows ---
        const string W = "Windows";
        if (d.OsCaption is not null)
            Add(W, "Version de Windows", d.IsWindows11 == true ? CheckStatus.Ok : CheckStatus.Attention,
                $"{d.OsCaption} {d.OsDisplayVersion} (build {d.OsBuild}{(d.OsUbr is > 0 ? "." + d.OsUbr : "")})",
                d.IsWindows11 == true ? null : "Windows 10 n'est plus pris en charge depuis octobre 2025 : vérifier la compatibilité Windows 11 (Préparation).");
        if (d.Activated is bool act)
            Add(W, "Activation", act ? CheckStatus.Ok : CheckStatus.Probleme, act ? "Windows est activé." : "Windows n'est pas activé.",
                act ? null : d.OemKeyPresent == true ? "Une clé du fabricant est présente dans le BIOS (Diagnostic › Clé Windows du BIOS)." : "Saisir une licence valide.");
        if (d.DaysSinceLastUpdate(now) is int days)
            Add(W, "Mises à jour", days <= 45 ? CheckStatus.Ok : days <= 90 ? CheckStatus.Attention : CheckStatus.Probleme,
                $"Dernière mise à jour installée le {d.LastUpdate} (il y a {days} jour(s)).", days <= 45 ? null : "Lancer Windows Update.");
        if (d.PendingReboot == true)
            Add(W, "Redémarrage en attente", CheckStatus.Attention, "Une installation attend un redémarrage.", "Redémarrer le PC avant de poursuivre.");
        if (d.UptimeHours is double up && up > 24 * 7)
            Add(W, "Durée depuis le dernier démarrage", CheckStatus.Info, $"{up / 24:0} jours sans redémarrage complet.", "Un redémarrage règle souvent les lenteurs.");
        if (d.StartupCount is int sc)
            Add(W, "Programmes au démarrage", sc > 15 ? CheckStatus.Attention : CheckStatus.Ok, $"{sc} programme(s) se lancent avec Windows.",
                sc > 15 ? "Désactiver les programmes inutiles (Maintenance › Programmes au démarrage)." : null);
        if (d.TempMb is long tmp && tmp > 2000)
            Add(W, "Fichiers temporaires", CheckStatus.Info, $"{tmp / 1024.0:0.0} Go de fichiers temporaires.", "Maintenance › Nettoyer Windows.");

        // --- Stabilité ---
        const string S = "Stabilité (30 derniers jours)";
        Add(S, "Écrans bleus", d.Crashes30d is > 0 ? CheckStatus.Probleme : CheckStatus.Ok,
            d.Crashes30d is > 0 ? $"{d.Crashes30d} plantage(s) du système." : "Aucun écran bleu.",
            d.Crashes30d is > 0 ? "Tester la mémoire, mettre à jour les pilotes, surveiller les températures." : null);
        if (d.UnexpectedShutdowns30d is > 0)
            Add(S, "Arrêts brutaux", d.UnexpectedShutdowns30d > 2 ? CheckStatus.Attention : CheckStatus.Info, $"{d.UnexpectedShutdowns30d} arrêt(s) sans extinction normale (coupure, bouton maintenu, plantage).",
                d.UnexpectedShutdowns30d > 2 ? "Vérifier l'alimentation, la batterie et les températures." : null);
        if (d.WheaErrors30d is > 0)
            Add(S, "Erreurs matérielles (WHEA)", CheckStatus.Attention, $"{d.WheaErrors30d} erreur(s) signalée(s) par le processeur, la mémoire ou le bus PCIe.", "Vérifier la mémoire, le processeur et désactiver tout surcadencement.");
        if (d.DiskErrors30d is > 0)
            Add(S, "Erreurs disque", CheckStatus.Attention, $"{d.DiskErrors30d} erreur(s) disque ou système de fichiers dans les journaux.", "Lancer une analyse de surface (Récupération).");
        if (d.AppCrashes30d is > 10)
            Add(S, "Plantages d'applications", CheckStatus.Info, $"{d.AppCrashes30d} plantage(s) d'applications.");
        if (d.DevicesInError.Count > 0)
            Add(S, "Périphériques en erreur", CheckStatus.Attention, string.Join(" · ", d.DevicesInError.Take(8).Select(x => $"{x.Name} ({x.Meaning})")),
                "Installer le pilote du fabricant ou Windows Update (pilotes).");
        else
            Add(S, "Périphériques", CheckStatus.Ok, "Aucun périphérique en erreur dans le Gestionnaire de périphériques.");

        // --- Sécurité ---
        const string Sec = "Sécurité";
        var avNames = new List<string>();
        if (d.DefenderRealtime == true) avNames.Add("Microsoft Defender");
        avNames.AddRange(d.OtherAntivirus.Where(a => a.Enabled).Select(a => a.Name));
        Add(Sec, "Antivirus", avNames.Count > 0 ? CheckStatus.Ok : CheckStatus.Probleme,
            avNames.Count > 0 ? $"Protection active : {string.Join(", ", avNames)}." : "Aucune protection antivirus active.",
            avNames.Count > 0 ? null : "Réactiver Microsoft Defender ou l'antivirus installé.");
        if (d.DefenderRealtime == true && d.DefenderSignatureAgeDays is int age && age > 7)
            Add(Sec, "Définitions antivirus", CheckStatus.Attention, $"Définitions Defender vieilles de {age} jours.", "Préparation › Mettre à jour Defender.");
        if (d.FirewallOff is { } fw)
            Add(Sec, "Pare-feu", fw.Count == 0 ? CheckStatus.Ok : CheckStatus.Probleme, fw.Count == 0 ? "Actif sur tous les profils." : $"Désactivé : {string.Join(", ", fw)}.", fw.Count == 0 ? null : "Réactiver le pare-feu.");
        if (d.UacEnabled == false)
            Add(Sec, "Contrôle de compte d'utilisateur", CheckStatus.Probleme, "UAC désactivé : tout programme s'exécute avec les droits complets.", "Réactiver l'UAC.");
        if (d.SecureBoot is bool sb)
            Add(Sec, "Démarrage sécurisé", sb ? CheckStatus.Ok : CheckStatus.Info, sb ? "Actif." : d.Uefi == true ? "Désactivé dans l'UEFI." : "Indisponible (démarrage BIOS hérité).");
        if (d.TpmPresent is bool tpm)
            Add(Sec, "Puce TPM", tpm && (d.TpmVersion ?? "").StartsWith('2') ? CheckStatus.Ok : CheckStatus.Info, tpm ? $"TPM {d.TpmVersion}." : "Aucune puce TPM active.");
        if (d.BitLockerProtection is int bl)
            Add(Sec, "Chiffrement BitLocker", CheckStatus.Info, bl == 1 ? "Le lecteur système est chiffré : noter la clé de récupération avant toute intervention sur le disque." : "Le lecteur système n'est pas chiffré.");

        // --- Matériel ---
        const string H = "Matériel";
        if (d.CpuName is not null)
            Add(H, "Processeur", CheckStatus.Info, $"{d.CpuName} · {d.CpuCores} cœurs / {d.CpuThreads} threads{(d.CpuMaxMhz is > 0 ? $" · {d.CpuMaxMhz / 1000.0:0.0#} GHz" : "")}");
        if (d.RamGb is double ram)
        {
            var mods = d.RamModules.Count > 0
                ? " · " + string.Join(" + ", d.RamModules.Select(m => $"{m.CapacityGb:0.#} Go{(m.SpeedMhz > 0 ? $" {m.SpeedMhz} MHz" : "")}")) + (d.RamSlots is int slots && slots > 0 ? $" ({d.RamModules.Count}/{slots} emplacements)" : "")
                : "";
            Add(H, "Mémoire vive", ram < 7.5 ? CheckStatus.Attention : CheckStatus.Ok, $"{ram:0.#} Go{mods}", ram < 7.5 ? "8 Go minimum conseillés." : null);
            if (d.RamModules.Count == 1 && d.RamSlots is > 1)
                Add(H, "Double canal", CheckStatus.Info, "Une seule barrette : la mémoire fonctionne en simple canal.", "Ajouter une barrette identique double le débit mémoire.");
        }
        foreach (var g in d.Gpus)
            Add(H, "Carte graphique", g.ErrorCode == 0 ? CheckStatus.Ok : CheckStatus.Attention,
                $"{g.Name}{(string.IsNullOrWhiteSpace(g.DriverVersion) ? "" : $" · pilote {g.DriverVersion}")}{(string.IsNullOrWhiteSpace(g.DriverDate) ? "" : $" du {g.DriverDate}")}",
                g.Name.Contains("Basic", StringComparison.OrdinalIgnoreCase) || g.Name.Contains("de base", StringComparison.OrdinalIgnoreCase) ? "Pilote graphique générique : installer le pilote du fabricant." : g.ErrorCode != 0 ? "Réinstaller le pilote graphique." : null);
        if (cpuTempC is double ct && ct > 0)
            Add(H, "Température processeur", ct >= 90 ? CheckStatus.Probleme : ct >= 80 ? CheckStatus.Attention : CheckStatus.Ok, $"{ct:0} °C au moment du diagnostic.",
                ct >= 80 ? "Dépoussiérer et vérifier la ventilation." : null);
        if (gpuTempC is double gt && gt > 0)
            Add(H, "Température carte graphique", gt >= 90 ? CheckStatus.Probleme : gt >= 80 ? CheckStatus.Attention : CheckStatus.Ok, $"{gt:0} °C au moment du diagnostic.");

        // --- Stockage ---
        const string St = "Stockage";
        foreach (var x in disks)
            Add(St, x.Model, DiskActions.ToStatus(x.Health),
                $"{x.Media} · état {SmartEvaluator.Label(x.Health)}{(x.LifePercent is int l ? $" · durée de vie {l} %" : "")}{(x.TemperatureC is int t ? $" · {t} °C" : "")}"
                + (x.Reasons.Count > 0 ? " · " + string.Join(" ", x.Reasons) : ""),
                x.Health == DiskHealth.Mauvais ? "Sauvegarder immédiatement et remplacer le disque." : x.Health == DiskHealth.Prudence ? "Sauvegarder les données et surveiller." : null);
        foreach (var v in d.Volumes)
            Add(St, $"Lecteur {v.Letter}{(string.IsNullOrWhiteSpace(v.Label) ? "" : $" ({v.Label})")}",
                v.FreePercent < 10 ? CheckStatus.Probleme : v.FreePercent < 20 ? CheckStatus.Attention : CheckStatus.Ok,
                $"{v.FreeGb.ToString("0", Fr)} Go libres sur {v.SizeGb.ToString("0", Fr)} Go ({v.FreePercent} %) · {v.FileSystem}",
                v.FreePercent < 20 ? "Libérer de l'espace (Maintenance › Nettoyer Windows)." : null);

        // --- Batterie ---
        if (d.BatteryPresent == true)
        {
            if (d.BatteryHealthPercent is int bh)
                Add("Batterie", "Usure de la batterie", bh >= 80 ? CheckStatus.Ok : bh >= 60 ? CheckStatus.Attention : CheckStatus.Probleme,
                    $"Capacité : {bh} % de l'origine ({d.BatteryFullMwh:N0} / {d.BatteryDesignMwh:N0} mWh){(d.BatteryCycles is > 0 ? $" · {d.BatteryCycles} cycles" : "")}.",
                    bh < 60 ? "Proposer le remplacement de la batterie." : null);
            else
                Add("Batterie", "Usure de la batterie", CheckStatus.Info, "Capacités non communiquées : voir Diagnostic › Batterie et énergie.");
        }

        // --- Réseau ---
        if (d.Internet is bool net)
            Add("Réseau", "Accès à Internet", net ? CheckStatus.Ok : CheckStatus.Attention, net ? "Connexion à Internet fonctionnelle." : "Internet injoignable.", net ? null : "Diagnostic › Test réseau.");

        // --- Performances mesurées ---
        if (bench?.Cpu is { } cpu) Add("Tests", "Processeur", CheckStatus.Info, $"{cpu.SingleThread:0} pts sur un cœur · {cpu.MultiThread:0} pts sur {cpu.Threads} threads (test du {cpu.Date:dd/MM/yyyy}).");
        if (bench?.Ram is { } r) Add("Tests", "Mémoire", CheckStatus.Info, $"Copie {r.CopyGBps:0.0} Go/s · latence {r.LatencyNs:0} ns (test du {r.Date:dd/MM/yyyy}).");
        if (bench?.Disk is { } db) Add("Tests", "Disque système", CheckStatus.Info, $"Lecture {db.SeqReadMBps:0} Mo/s · écriture {db.SeqWriteMBps:0} Mo/s · 4 Ko : {db.Random4kReadIops:0} IOPS (test du {db.Date:dd/MM/yyyy}).");
        if (bench?.Gpu is { } gb) Add("Tests", "Carte graphique", CheckStatus.Info, $"{gb.Adapter} : {gb.Gflops:0} GFLOPS{(gb.MaxTemperatureC is double mt ? $" · {mt:0} °C au maximum" : "")} (test du {gb.Date:dd/MM/yyyy}).");

        return list;
    }
}
