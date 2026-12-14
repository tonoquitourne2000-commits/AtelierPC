using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Reports;

namespace AtelierPC.Core.Diagnostics;

public static class DiagnosticAnalyzer
{
	private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

	public static List<CheckItem> Analyze(DiagnosticData d, IReadOnlyList<DiskHealthLine> disks, BenchResults? bench, double? cpuTempC, double? gpuTempC, DateTime now)
	{
		List<CheckItem> list = new List<CheckItem>();
		int? osUbr;
		if (d.OsCaption != null)
		{
			int s = ((d.IsWindows11 != true) ? 2 : 0);
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(10, 4);
			defaultInterpolatedStringHandler.AppendFormatted(d.OsCaption);
			defaultInterpolatedStringHandler.AppendLiteral(" ");
			defaultInterpolatedStringHandler.AppendFormatted(d.OsDisplayVersion);
			defaultInterpolatedStringHandler.AppendLiteral(" (build ");
			defaultInterpolatedStringHandler.AppendFormatted(d.OsBuild);
			osUbr = d.OsUbr;
			defaultInterpolatedStringHandler.AppendFormatted((osUbr.HasValue && osUbr.GetValueOrDefault() > 0) ? ("." + d.OsUbr) : "");
			defaultInterpolatedStringHandler.AppendLiteral(")");
			Add("Windows", "Version de Windows", (CheckStatus)s, defaultInterpolatedStringHandler.ToStringAndClear(), (d.IsWindows11 == true) ? null : "Windows 10 n'est plus pris en charge depuis octobre 2025 : vérifier la compatibilité Windows 11 (Préparation).");
		}
		bool? activated = d.Activated;
		if (activated.HasValue)
		{
			bool valueOrDefault = activated == true;
			int s2 = ((!valueOrDefault) ? 3 : 0);
			string detail = (valueOrDefault ? "Windows est activé." : "Windows n'est pas activé.");
			string? advice;
			if (valueOrDefault)
			{
				advice = null;
			}
			else
			{
				advice = ((d.OemKeyPresent == true) ? "Une clé du fabricant est présente dans le BIOS (Diagnostic › Clé Windows du BIOS)." : "Saisir une licence valide.");
			}
			Add("Windows", "Activation", (CheckStatus)s2, detail, advice);
		}
		osUbr = d.DaysSinceLastUpdate(now);
		if (osUbr.HasValue)
		{
			int valueOrDefault2 = osUbr.GetValueOrDefault();
			Add("Windows", "Mises à jour", (valueOrDefault2 > 45) ? ((valueOrDefault2 <= 90) ? CheckStatus.Attention : CheckStatus.Probleme) : CheckStatus.Ok, $"Dernière mise à jour installée le {d.LastUpdate} (il y a {valueOrDefault2} jour(s)).", (valueOrDefault2 <= 45) ? null : "Lancer Windows Update.");
		}
		if (d.PendingReboot == true)
		{
			Add("Windows", "Redémarrage en attente", CheckStatus.Attention, "Une installation attend un redémarrage.", "Redémarrer le PC avant de poursuivre.");
		}
		double? uptimeHours = d.UptimeHours;
		if (uptimeHours.HasValue)
		{
			double valueOrDefault3 = uptimeHours.GetValueOrDefault();
			if (valueOrDefault3 > 168.0)
			{
				Add("Windows", "Durée depuis le dernier démarrage", CheckStatus.Info, $"{valueOrDefault3 / 24.0:0} jours sans redémarrage complet.", "Un redémarrage règle souvent les lenteurs.");
			}
		}
		osUbr = d.StartupCount;
		if (osUbr.HasValue)
		{
			int valueOrDefault4 = osUbr.GetValueOrDefault();
			Add("Windows", "Programmes au démarrage", (valueOrDefault4 > 15) ? CheckStatus.Attention : CheckStatus.Ok, $"{valueOrDefault4} programme(s) se lancent avec Windows.", (valueOrDefault4 > 15) ? "Désactiver les programmes inutiles (Maintenance › Programmes au démarrage)." : null);
		}
		long? tempMb = d.TempMb;
		if (tempMb.HasValue)
		{
			long valueOrDefault5 = tempMb.GetValueOrDefault();
			if (valueOrDefault5 > 2000)
			{
				Add("Windows", "Fichiers temporaires", CheckStatus.Info, $"{(double)valueOrDefault5 / 1024.0:0.0} Go de fichiers temporaires.", "Maintenance › Nettoyer Windows.");
			}
		}
		osUbr = d.Crashes30d;
		int s3 = ((osUbr.HasValue && osUbr.GetValueOrDefault() > 0) ? 3 : 0);
		osUbr = d.Crashes30d;
		string detail2 = ((osUbr.HasValue && osUbr.GetValueOrDefault() > 0) ? $"{d.Crashes30d} plantage(s) du système." : "Aucun écran bleu.");
		osUbr = d.Crashes30d;
		Add("Stabilité (30 derniers jours)", "Écrans bleus", (CheckStatus)s3, detail2, (osUbr.HasValue && osUbr.GetValueOrDefault() > 0) ? "Tester la mémoire, mettre à jour les pilotes, surveiller les températures." : null);
		osUbr = d.UnexpectedShutdowns30d;
		if (osUbr.HasValue && osUbr.GetValueOrDefault() > 0)
		{
			Add("Stabilité (30 derniers jours)", "Arrêts brutaux", (!(d.UnexpectedShutdowns30d > 2)) ? CheckStatus.Info : CheckStatus.Attention, $"{d.UnexpectedShutdowns30d} arrêt(s) sans extinction normale (coupure, bouton maintenu, plantage).", (d.UnexpectedShutdowns30d > 2) ? "Vérifier l'alimentation, la batterie et les températures." : null);
		}
		osUbr = d.WheaErrors30d;
		if (osUbr.HasValue && osUbr.GetValueOrDefault() > 0)
		{
			Add("Stabilité (30 derniers jours)", "Erreurs matérielles (WHEA)", CheckStatus.Attention, $"{d.WheaErrors30d} erreur(s) signalée(s) par le processeur, la mémoire ou le bus PCIe.", "Vérifier la mémoire, le processeur et désactiver tout surcadencement.");
		}
		osUbr = d.DiskErrors30d;
		if (osUbr.HasValue && osUbr.GetValueOrDefault() > 0)
		{
			Add("Stabilité (30 derniers jours)", "Erreurs disque", CheckStatus.Attention, $"{d.DiskErrors30d} erreur(s) disque ou système de fichiers dans les journaux.", "Lancer une analyse de surface (Récupération).");
		}
		osUbr = d.AppCrashes30d;
		if (osUbr.HasValue && osUbr.GetValueOrDefault() > 10)
		{
			Add("Stabilité (30 derniers jours)", "Plantages d'applications", CheckStatus.Info, $"{d.AppCrashes30d} plantage(s) d'applications.");
		}
		if (d.DevicesInError.Count > 0)
		{
			Add("Stabilité (30 derniers jours)", "Périphériques en erreur", CheckStatus.Attention, string.Join(" · ", from x in d.DevicesInError.Take(8)
				select x.Name + " (" + x.Meaning + ")"), "Installer le pilote du fabricant ou Windows Update (pilotes).");
		}
		else
		{
			Add("Stabilité (30 derniers jours)", "Périphériques", CheckStatus.Ok, "Aucun périphérique en erreur dans le Gestionnaire de périphériques.");
		}
		List<string> list2 = new List<string>();
		if (d.DefenderRealtime == true)
		{
			list2.Add("Microsoft Defender");
		}
		list2.AddRange(from a in d.OtherAntivirus
			where a.Enabled
			select a.Name);
		Add("Sécurité", "Antivirus", (list2.Count <= 0) ? CheckStatus.Probleme : CheckStatus.Ok, (list2.Count > 0) ? ("Protection active : " + string.Join(", ", list2) + ".") : "Aucune protection antivirus active.", (list2.Count > 0) ? null : "Réactiver Microsoft Defender ou l'antivirus installé.");
		if (d.DefenderRealtime == true)
		{
			osUbr = d.DefenderSignatureAgeDays;
			if (osUbr.HasValue)
			{
				int valueOrDefault6 = osUbr.GetValueOrDefault();
				if (valueOrDefault6 > 7)
				{
					Add("Sécurité", "Définitions antivirus", CheckStatus.Attention, $"Définitions Defender vieilles de {valueOrDefault6} jours.", "Préparation › Mettre à jour Defender.");
				}
			}
		}
		List<string> firewallOff = d.FirewallOff;
		if (firewallOff != null)
		{
			Add("Sécurité", "Pare-feu", (firewallOff.Count != 0) ? CheckStatus.Probleme : CheckStatus.Ok, (firewallOff.Count == 0) ? "Actif sur tous les profils." : ("Désactivé : " + string.Join(", ", firewallOff) + "."), (firewallOff.Count == 0) ? null : "Réactiver le pare-feu.");
		}
		if (d.UacEnabled == false)
		{
			Add("Sécurité", "Contrôle de compte d'utilisateur", CheckStatus.Probleme, "UAC désactivé : tout programme s'exécute avec les droits complets.", "Réactiver l'UAC.");
		}
		activated = d.SecureBoot;
		if (activated.HasValue)
		{
			bool valueOrDefault7 = activated == true;
			bool s4 = !valueOrDefault7;
			string detail3;
			if (valueOrDefault7)
			{
				detail3 = "Actif.";
			}
			else
			{
				detail3 = ((d.Uefi == true) ? "Désactivé dans l'UEFI." : "Indisponible (démarrage BIOS hérité).");
			}
			Add("Sécurité", "Démarrage sécurisé", s4 ? CheckStatus.Info : CheckStatus.Ok, detail3);
		}
		activated = d.TpmPresent;
		if (activated.HasValue)
		{
			bool valueOrDefault8 = activated == true;
			Add("Sécurité", "Puce TPM", (!valueOrDefault8 || !(d.TpmVersion ?? "").StartsWith('2')) ? CheckStatus.Info : CheckStatus.Ok, valueOrDefault8 ? ("TPM " + d.TpmVersion + ".") : "Aucune puce TPM active.");
		}
		osUbr = d.BitLockerProtection;
		if (osUbr.HasValue)
		{
			int valueOrDefault9 = osUbr.GetValueOrDefault();
			Add("Sécurité", "Chiffrement BitLocker", CheckStatus.Info, (valueOrDefault9 == 1) ? "Le lecteur système est chiffré : noter la clé de récupération avant toute intervention sur le disque." : "Le lecteur système n'est pas chiffré.");
		}
		if (d.CpuName != null)
		{
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler2 = new DefaultInterpolatedStringHandler(20, 4);
			defaultInterpolatedStringHandler2.AppendFormatted(d.CpuName);
			defaultInterpolatedStringHandler2.AppendLiteral(" · ");
			defaultInterpolatedStringHandler2.AppendFormatted(d.CpuCores);
			defaultInterpolatedStringHandler2.AppendLiteral(" cœurs / ");
			defaultInterpolatedStringHandler2.AppendFormatted(d.CpuThreads);
			defaultInterpolatedStringHandler2.AppendLiteral(" threads");
			osUbr = d.CpuMaxMhz;
			defaultInterpolatedStringHandler2.AppendFormatted((osUbr.HasValue && osUbr.GetValueOrDefault() > 0) ? $" · {(double?)d.CpuMaxMhz / 1000.0:0.0#} GHz" : "");
			Add("Matériel", "Processeur", CheckStatus.Info, defaultInterpolatedStringHandler2.ToStringAndClear());
		}
		uptimeHours = d.RamGb;
		double valueOrDefault10;
		string text;
		string text2;
		string text3;
		if (uptimeHours.HasValue)
		{
			valueOrDefault10 = uptimeHours.GetValueOrDefault();
			if (d.RamModules.Count <= 0)
			{
				text = "";
				goto IL_0b27;
			}
			text2 = string.Join(" + ", d.RamModules.Select((RamModule m) => $"{m.CapacityGb:0.#} Go{((m.SpeedMhz > 0) ? $" {m.SpeedMhz} MHz" : "")}"));
			osUbr = d.RamSlots;
			if (osUbr.HasValue)
			{
				int valueOrDefault11 = osUbr.GetValueOrDefault();
				if (valueOrDefault11 > 0)
				{
					text3 = $" ({d.RamModules.Count}/{valueOrDefault11} emplacements)";
					goto IL_0b22;
				}
			}
			text3 = "";
			goto IL_0b22;
		}
		goto IL_0bd8;
		IL_0b27:
		string value = text;
		Add("Matériel", "Mémoire vive", (valueOrDefault10 < 7.5) ? CheckStatus.Attention : CheckStatus.Ok, $"{valueOrDefault10:0.#} Go{value}", (valueOrDefault10 < 7.5) ? "8 Go minimum conseillés." : null);
		if (d.RamModules.Count == 1)
		{
			osUbr = d.RamSlots;
			if (osUbr.HasValue && osUbr.GetValueOrDefault() > 1)
			{
				Add("Matériel", "Double canal", CheckStatus.Info, "Une seule barrette : la mémoire fonctionne en simple canal.", "Ajouter une barrette identique double le débit mémoire.");
			}
		}
		goto IL_0bd8;
		IL_0bd8:
		foreach (GpuInfo gpu in d.Gpus)
		{
			int s5 = ((gpu.ErrorCode != 0) ? 2 : 0);
			string detail4 = gpu.Name + (string.IsNullOrWhiteSpace(gpu.DriverVersion) ? "" : (" · pilote " + gpu.DriverVersion)) + (string.IsNullOrWhiteSpace(gpu.DriverDate) ? "" : (" du " + gpu.DriverDate));
			string? advice2;
			if (gpu.Name.Contains("Basic", StringComparison.OrdinalIgnoreCase) || gpu.Name.Contains("de base", StringComparison.OrdinalIgnoreCase))
			{
				advice2 = "Pilote graphique générique : installer le pilote du fabricant.";
			}
			else
			{
				advice2 = ((gpu.ErrorCode != 0) ? "Réinstaller le pilote graphique." : null);
			}
			Add("Matériel", "Carte graphique", (CheckStatus)s5, detail4, advice2);
		}
		if (cpuTempC.HasValue)
		{
			double valueOrDefault12 = cpuTempC.GetValueOrDefault();
			if (valueOrDefault12 > 0.0)
			{
				Add("Matériel", "Température processeur", (valueOrDefault12 >= 90.0) ? CheckStatus.Probleme : ((valueOrDefault12 >= 80.0) ? CheckStatus.Attention : CheckStatus.Ok), $"{valueOrDefault12:0} °C au moment du diagnostic.", (valueOrDefault12 >= 80.0) ? "Dépoussiérer et vérifier la ventilation." : null);
			}
		}
		if (gpuTempC.HasValue)
		{
			double valueOrDefault13 = gpuTempC.GetValueOrDefault();
			if (valueOrDefault13 > 0.0)
			{
				Add("Matériel", "Température carte graphique", (valueOrDefault13 >= 90.0) ? CheckStatus.Probleme : ((valueOrDefault13 >= 80.0) ? CheckStatus.Attention : CheckStatus.Ok), $"{valueOrDefault13:0} °C au moment du diagnostic.");
			}
		}
		foreach (DiskHealthLine disk in disks)
		{
			string model = disk.Model;
			CheckStatus s6 = DiskActions.ToStatus(disk.Health);
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler3 = new DefaultInterpolatedStringHandler(8, 4);
			defaultInterpolatedStringHandler3.AppendFormatted(disk.Media);
			defaultInterpolatedStringHandler3.AppendLiteral(" · état ");
			defaultInterpolatedStringHandler3.AppendFormatted(SmartEvaluator.Label(disk.Health));
			osUbr = disk.LifePercent;
			string value2;
			if (osUbr.HasValue)
			{
				int valueOrDefault14 = osUbr.GetValueOrDefault();
				value2 = $" · durée de vie {valueOrDefault14} %";
			}
			else
			{
				value2 = "";
			}
			defaultInterpolatedStringHandler3.AppendFormatted(value2);
			osUbr = disk.TemperatureC;
			string value3;
			if (osUbr.HasValue)
			{
				int valueOrDefault15 = osUbr.GetValueOrDefault();
				value3 = $" · {valueOrDefault15} °C";
			}
			else
			{
				value3 = "";
			}
			defaultInterpolatedStringHandler3.AppendFormatted(value3);
			string detail5 = defaultInterpolatedStringHandler3.ToStringAndClear() + ((disk.Reasons.Count > 0) ? (" · " + string.Join(" ", disk.Reasons)) : "");
			string? advice3;
			if (disk.Health == DiskHealth.Mauvais)
			{
				advice3 = "Sauvegarder immédiatement et remplacer le disque.";
			}
			else
			{
				advice3 = ((disk.Health == DiskHealth.Prudence) ? "Sauvegarder les données et surveiller." : null);
			}
			Add("Stockage", model, s6, detail5, advice3);
		}
		foreach (VolumeInfo volume in d.Volumes)
		{
			Add("Stockage", "Lecteur " + volume.Letter + (string.IsNullOrWhiteSpace(volume.Label) ? "" : (" (" + volume.Label + ")")), (volume.FreePercent < 10) ? CheckStatus.Probleme : ((volume.FreePercent < 20) ? CheckStatus.Attention : CheckStatus.Ok), $"{volume.FreeGb.ToString("0", Fr)} Go libres sur {volume.SizeGb.ToString("0", Fr)} Go ({volume.FreePercent} %) · {volume.FileSystem}", (volume.FreePercent < 20) ? "Libérer de l'espace (Maintenance › Nettoyer Windows)." : null);
		}
		if (d.BatteryPresent == true)
		{
			osUbr = d.BatteryHealthPercent;
			if (osUbr.HasValue)
			{
				int valueOrDefault16 = osUbr.GetValueOrDefault();
				int s7 = ((valueOrDefault16 < 80) ? ((valueOrDefault16 >= 60) ? 2 : 3) : 0);
				DefaultInterpolatedStringHandler defaultInterpolatedStringHandler4 = new DefaultInterpolatedStringHandler(37, 4);
				defaultInterpolatedStringHandler4.AppendLiteral("Capacité : ");
				defaultInterpolatedStringHandler4.AppendFormatted(valueOrDefault16);
				defaultInterpolatedStringHandler4.AppendLiteral(" % de l'origine (");
				defaultInterpolatedStringHandler4.AppendFormatted(d.BatteryFullMwh, "N0");
				defaultInterpolatedStringHandler4.AppendLiteral(" / ");
				defaultInterpolatedStringHandler4.AppendFormatted(d.BatteryDesignMwh, "N0");
				defaultInterpolatedStringHandler4.AppendLiteral(" mWh)");
				osUbr = d.BatteryCycles;
				defaultInterpolatedStringHandler4.AppendFormatted((osUbr.HasValue && osUbr.GetValueOrDefault() > 0) ? $" · {d.BatteryCycles} cycles" : "");
				defaultInterpolatedStringHandler4.AppendLiteral(".");
				Add("Batterie", "Usure de la batterie", (CheckStatus)s7, defaultInterpolatedStringHandler4.ToStringAndClear(), (valueOrDefault16 < 60) ? "Proposer le remplacement de la batterie." : null);
			}
			else
			{
				Add("Batterie", "Usure de la batterie", CheckStatus.Info, "Capacités non communiquées : voir Diagnostic › Batterie et énergie.");
			}
		}
		activated = d.Internet;
		if (activated.HasValue)
		{
			bool valueOrDefault17 = activated == true;
			Add("Réseau", "Accès à Internet", (!valueOrDefault17) ? CheckStatus.Attention : CheckStatus.Ok, valueOrDefault17 ? "Connexion à Internet fonctionnelle." : "Internet injoignable.", valueOrDefault17 ? null : "Diagnostic › Test réseau.");
		}
		CpuBenchResult cpuBenchResult = bench?.Cpu;
		if (cpuBenchResult != null)
		{
			Add("Tests", "Processeur", CheckStatus.Info, $"{cpuBenchResult.SingleThread:0} pts sur un cœur · {cpuBenchResult.MultiThread:0} pts sur {cpuBenchResult.Threads} threads (test du {cpuBenchResult.Date:dd/MM/yyyy}).");
		}
		RamBenchResult ramBenchResult = bench?.Ram;
		if (ramBenchResult != null)
		{
			Add("Tests", "Mémoire", CheckStatus.Info, $"Copie {ramBenchResult.CopyGBps:0.0} Go/s · latence {ramBenchResult.LatencyNs:0} ns (test du {ramBenchResult.Date:dd/MM/yyyy}).");
		}
		DiskBenchResult diskBenchResult = bench?.Disk;
		if (diskBenchResult != null)
		{
			Add("Tests", "Disque système", CheckStatus.Info, $"Lecture {diskBenchResult.SeqReadMBps:0} Mo/s · écriture {diskBenchResult.SeqWriteMBps:0} Mo/s · 4 Ko : {diskBenchResult.Random4kReadIops:0} IOPS (test du {diskBenchResult.Date:dd/MM/yyyy}).");
		}
		GpuBenchResult gpuBenchResult = bench?.Gpu;
		if (gpuBenchResult != null)
		{
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler5 = new DefaultInterpolatedStringHandler(22, 4);
			defaultInterpolatedStringHandler5.AppendFormatted(gpuBenchResult.Adapter);
			defaultInterpolatedStringHandler5.AppendLiteral(" : ");
			defaultInterpolatedStringHandler5.AppendFormatted(gpuBenchResult.Gflops, "0");
			defaultInterpolatedStringHandler5.AppendLiteral(" GFLOPS");
			double? maxTemperatureC = gpuBenchResult.MaxTemperatureC;
			string value4;
			if (maxTemperatureC.HasValue)
			{
				double valueOrDefault18 = maxTemperatureC.GetValueOrDefault();
				value4 = $" · {valueOrDefault18:0} °C au maximum";
			}
			else
			{
				value4 = "";
			}
			defaultInterpolatedStringHandler5.AppendFormatted(value4);
			defaultInterpolatedStringHandler5.AppendLiteral(" (test du ");
			defaultInterpolatedStringHandler5.AppendFormatted(gpuBenchResult.Date, "dd/MM/yyyy");
			defaultInterpolatedStringHandler5.AppendLiteral(").");
			Add("Tests", "Carte graphique", CheckStatus.Info, defaultInterpolatedStringHandler5.ToStringAndClear());
		}
		return list;
		IL_0b22:
		text = " · " + text2 + text3;
		goto IL_0b27;
		void Add(string cat, string title, CheckStatus status, string detail6, string? advice4 = null)
		{
			list.Add(new CheckItem(cat, title, status, detail6, advice4));
		}
	}
}
