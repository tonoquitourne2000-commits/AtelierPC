using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AtelierPC.Core.Actions;
using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Info;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;
using AtelierPC.Core.Reports;
using Microsoft.Win32;

namespace AtelierPC.Core.Disks;

public static class DiskActions
{
	public const string SmartId = "smart-analyser";

	public const string QuickScanId = "surface-rapide";

	public const string FullScanId = "surface-complete";

	public const string RescueId = "sauvetage-donnees";

	private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

	public static Func<int, long, IBlockReader> OpenDisk { get; set; } = (int n, long len) => new PhysicalDiskReader(PhysicalDiskReader.PathFor(n), len);

	public static IEnumerable<ActionDefinition> Create()
	{
		yield return new ActionDefinition
		{
			Id = "smart-analyser",
			Title = "Santé SMART des disques",
			Description = "Lit les données SMART de tous les disques (SATA, NVMe et la plupart des boîtiers USB) : état, durée de vie restante, secteurs défectueux, température, heures d'utilisation. Crée un rapport HTML sur la clé.",
			Page = AppPage.Recuperation,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Analyser",
			EstimatedDuration = "Quelques secondes",
			Note = "Lecture seule : rien n'est écrit sur les disques.",
			Run = RunSmart
		};
		yield return new ActionDefinition
		{
			Id = "surface-rapide",
			Title = "Analyse de surface rapide",
			Description = "Lit un échantillon réparti sur toute la surface du disque choisi (plus le début et la fin) pour repérer les zones illisibles ou lentes. Crée un rapport HTML sur la clé.",
			Page = AppPage.Recuperation,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Analyser",
			Input = ActionInputKind.Disk,
			Cancellable = true,
			EstimatedDuration = "2 à 10 min",
			Note = "Lecture seule : aucune écriture, aucune réparation.",
			Run = (ActionContext ctx) => RunSurface(ctx, ScanMode.Rapide)
		};
		yield return new ActionDefinition
		{
			Id = "surface-complete",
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
			Run = (ActionContext ctx) => RunSurface(ctx, ScanMode.Complete)
		};
		yield return new ActionDefinition
		{
			Id = "sauvetage-donnees",
			Title = "Sauvetage de données",
			Description = "Copie un dossier (ou un disque entier) vers une destination sûre avec Robocopy : les fichiers illisibles sont passés après une seule nouvelle tentative et listés dans un journal.",
			Page = AppPage.Recuperation,
			Risk = RiskLevel.ModifieLeSysteme,
			RunLabel = "Choisir et copier",
			Input = ActionInputKind.FolderPair,
			Cancellable = true,
			EstimatedDuration = "Selon le volume",
			Note = "La source n'est jamais modifiée. La destination doit se trouver sur un autre disque.",
			Run = RunRescue
		};
	}

	public static string SummaryFile(KitPaths paths, string machine)
	{
		return Path.Combine(paths.StateDir, FileLogSink.SafeName(machine) + "_disques.json");
	}

	public static DiskHealthSummary? LoadSummary(KitPaths paths, string machine)
	{
		string path = SummaryFile(paths, machine);
		if (!File.Exists(path))
		{
			return null;
		}
		JsonStore.LoadResult<DiskHealthSummary> loadResult = JsonStore.Load(path, () => (DiskHealthSummary)null);
		if (loadResult.Error != null)
		{
			return null;
		}
		return loadResult.Value;
	}

	public static async Task<List<DiskHealthEntry>> ReadHealth(ActionContext ctx, IReadOnlyList<DiskInfo>? disks = null)
	{
		string smartctl = SmartService.FindSmartctl(ctx.Paths);
		if (smartctl == null)
		{
			return new List<DiskHealthEntry>();
		}
		if (disks == null)
		{
			disks = await RecoveryActions.ReadDisks(ctx).ConfigureAwait(continueOnCapturedContext: false);
		}
		List<DiskHealthEntry> list = new List<DiskHealthEntry>();
		foreach (SmartReport item in await SmartService.ReadAllAsync(ctx, smartctl).ConfigureAwait(continueOnCapturedContext: false))
		{
			list.Add(new DiskHealthEntry(DiskMatcher.Match(item, disks), item, SmartEvaluator.Evaluate(item)));
		}
		return list.OrderBy((DiskHealthEntry e) => e.Disk?.Number ?? int.MaxValue).ToList();
	}

	public static DiskHealthSummary ToSummary(IEnumerable<DiskHealthEntry> entries, DateTime date)
	{
		return new DiskHealthSummary
		{
			Date = date,
			Disks = entries.Select((DiskHealthEntry e) => new DiskHealthLine
			{
				Number = e.Disk?.Number,
				Model = (e.Smart.Model ?? e.Disk?.FriendlyName ?? e.Smart.DeviceName),
				Media = e.Smart.MediaLabel,
				Health = e.Evaluation.Health,
				LifePercent = e.Evaluation.LifePercent,
				TemperatureC = e.Smart.TemperatureC,
				IsSystem = (e.Disk?.IsProtectedSystemDisk ?? false),
				IsSsd = e.Smart.IsSsd,
				IsNvme = e.Smart.IsNvme,
				Reasons = e.Evaluation.Reasons.ToList()
			}).ToList()
		};
	}

	public static async Task<ActionResult> RunSmart(ActionContext ctx)
	{
		if (SmartService.FindSmartctl(ctx.Paths) == null)
		{
			ctx.Warn("smartctl.exe introuvable (Outils\\smartmontools\\smartctl.exe) : lecture simplifiée par Windows.");
			ActionResult actionResult = (await ctx.RunScript("DiskHealth.ps1", null, readOnly: true).ConfigureAwait(continueOnCapturedContext: false)).ToActionResult("Santé des disques");
			return (actionResult.Status == ActionStatus.Echec) ? actionResult : ActionResult.Warning("Outil SMART absent de la clé : seul l'état résumé de Windows a été lu. " + actionResult.Message);
		}
		ctx.Step("Liste des disques");
		List<DiskInfo> disks = await RecoveryActions.ReadDisks(ctx).ConfigureAwait(continueOnCapturedContext: false);
		ctx.Step("Lecture des données SMART");
		List<DiskHealthEntry> list = await ReadHealth(ctx, disks).ConfigureAwait(continueOnCapturedContext: false);
		if (list.Count == 0)
		{
			return ActionResult.Warning("Aucun disque n'a répondu aux commandes SMART (adaptateur USB non compatible ou pilote RAID ?).");
		}
		string text = ctx.MachineName;
		if (OperatingSystem.IsWindows())
		{
			try
			{
				string text2 = Registry.GetValue("HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Cryptography", "MachineGuid", null) as string;
				text = (string.IsNullOrWhiteSpace(text2) ? "" : (text + "|" + text2));
			}
			catch
			{
				text = "";
			}
		}
		DriveTrend.Record(list, ctx.Paths.StateDir, text, ctx.Now());
		foreach (DiskHealthEntry item in list)
		{
			if (item.Alert)
			{
				ctx.Warn(item.Title + " · " + item.Trend);
			}
			else
			{
				ctx.Info(item.Trend);
			}
			string text3 = $"{item.Title} · {item.Smart.MediaLabel} · état {item.Evaluation.HealthLabel}";
			int? lifePercent = item.Evaluation.LifePercent;
			string text4;
			if (lifePercent.HasValue)
			{
				int valueOrDefault = lifePercent.GetValueOrDefault();
				text4 = $" · durée de vie {valueOrDefault} %";
			}
			else
			{
				text4 = "";
			}
			lifePercent = item.Smart.TemperatureC;
			string text5;
			if (lifePercent.HasValue)
			{
				int valueOrDefault2 = lifePercent.GetValueOrDefault();
				text5 = $" · {valueOrDefault2} °C";
			}
			else
			{
				text5 = "";
			}
			long? powerOnHours = item.Smart.PowerOnHours;
			string message = text3 + text4 + text5 + ((!powerOnHours.HasValue) ? "" : (" · " + powerOnHours.GetValueOrDefault().ToString("N0", Fr) + " h"));
			switch (item.Evaluation.Health)
			{
			case DiskHealth.Mauvais:
				ctx.Error(message);
				break;
			case DiskHealth.Inconnu:
			case DiskHealth.Prudence:
				ctx.Warn(message);
				break;
			default:
				ctx.Ok(message);
				break;
			}
			foreach (string reason in item.Evaluation.Reasons)
			{
				ctx.Info("  " + reason);
			}
		}
		DateTime dateTime = ctx.Now();
		JsonStore.Save(SummaryFile(ctx.Paths, ctx.MachineName), ToSummary(list, dateTime));
		string text6 = null;
		try
		{
			text6 = SaveSmartReport(ctx, list, dateTime);
			ctx.Info("Rapport : " + text6);
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			ctx.Warn("Rapport non enregistré : " + ex.Message);
		}
		List<DiskHealthEntry> list2 = list.Where((DiskHealthEntry e) => e.Evaluation.Health == DiskHealth.Mauvais).ToList();
		List<DiskHealthEntry> list3 = list.Where((DiskHealthEntry e) => e.Evaluation.Health == DiskHealth.Prudence).ToList();
		ActionResult actionResult2;
		if (list2.Count > 0)
		{
			actionResult2 = ActionResult.Warning($"{list2.Count} disque(s) en MAUVAIS état : {string.Join(", ", list2.Select((DiskHealthEntry b) => b.Title))}. Sauvegarder les données sans attendre.");
		}
		else if (list3.Count > 0)
		{
			actionResult2 = ActionResult.Warning($"{list3.Count} disque(s) à surveiller (prudence) : {string.Join(", ", list3.Select((DiskHealthEntry b) => b.Title))}.");
		}
		else
		{
			actionResult2 = (list.Any((DiskHealthEntry e) => e.Alert || e.Evaluation.Health == DiskHealth.Inconnu) ? ActionResult.Warning("Évolution à vérifier ou données incomplètes. Consulter le suivi SMART.") : ActionResult.Ok($"{list.Count} disque(s) analysé(s) · aucune alerte SMART."));
		}
		return actionResult2 with
		{
			Data = list,
			OutputPath = text6
		};
	}

	public static string SaveSmartReport(ActionContext ctx, IReadOnlyList<DiskHealthEntry> entries, DateTime now)
	{
		HtmlReport htmlReport = new HtmlReport("Santé des disques", ctx.MachineName + " · technicien : " + ctx.Technician, ctx.Settings.Brand.Company);
		AppendSmart(htmlReport, entries);
		string path = Path.Combine(ctx.Paths.ReportFolder(ctx.MachineName, now), $"Sante_disques_{now:HHmmss}.html");
		return htmlReport.Save(path, now);
	}

	public static void AppendSmart(HtmlReport html, IReadOnlyList<DiskHealthEntry> entries)
	{
		foreach (DiskHealthEntry entry in entries)
		{
			SmartReport smart = entry.Smart;
			html.Section(entry.Title);
			html.Checks(new CheckItem[1]
			{
				new CheckItem("Disque", "État : " + entry.Evaluation.HealthLabel, ToStatus(entry.Evaluation.Health), (entry.Evaluation.Reasons.Count != 0) ? string.Join(" ", entry.Evaluation.Reasons) : ((entry.Evaluation.Health == DiskHealth.Inconnu) ? "Non disponible" : "Aucune anomalie SMART signalée."), (entry.Evaluation.Advice.Count == 0) ? null : string.Join(" ", entry.Evaluation.Advice))
			});
			(string, string)[] array = new (string, string)[12]
			{
				("Suivi", entry.Trend),
				("Type", smart.MediaLabel),
				("Modèle", smart.Model),
				("N° de série", smart.Serial),
				("Micrologiciel", smart.Firmware),
				("Capacité", (smart.CapacityBytes > 0) ? DiskInfo.FormatSize((double)smart.CapacityBytes / 1000000000.0) : null),
				("Disque Windows", (entry.Disk == null) ? null : $"Disque {entry.Disk.Number}{(entry.Disk.IsProtectedSystemDisk ? " (porte Windows)" : "")}{(string.IsNullOrWhiteSpace(entry.Disk.Letters) ? "" : (" · " + entry.Disk.Letters))}"),
				default,
				default,
				default,
				default,
				default
			};
			int? lifePercent = entry.Evaluation.LifePercent;
			object item;
			if (lifePercent.HasValue)
			{
				int valueOrDefault = lifePercent.GetValueOrDefault();
				item = $"{valueOrDefault} %";
			}
			else
			{
				item = null;
			}
			array[7] = ("Durée de vie restante", (string)item);
			double? terabytesWritten = entry.Evaluation.TerabytesWritten;
			array[8] = ("Volume écrit", (!terabytesWritten.HasValue) ? null : (terabytesWritten.GetValueOrDefault().ToString("0.0", Fr) + " To"));
			lifePercent = smart.TemperatureC;
			object item2;
			if (lifePercent.HasValue)
			{
				int valueOrDefault2 = lifePercent.GetValueOrDefault();
				item2 = $"{valueOrDefault2} °C";
			}
			else
			{
				item2 = null;
			}
			array[9] = ("Température", (string)item2);
			long? powerOnHours = smart.PowerOnHours;
			object item3;
			if (powerOnHours.HasValue)
			{
				long valueOrDefault3 = powerOnHours.GetValueOrDefault();
				item3 = valueOrDefault3.ToString("N0", Fr) + " h (" + ((double)valueOrDefault3 / 24.0 / 365.0).ToString("0.0", Fr) + " ans)";
			}
			else
			{
				item3 = null;
			}
			array[10] = ("Heures de fonctionnement", (string)item3);
			array[11] = ("Mises sous tension", smart.PowerCycles?.ToString("N0", Fr));
			html.KeyValues(array);
			if (entry.History.Count > 1)
			{
				html.Table(new string[1] { "12 derniers relevés au maximum · tiret = non disponible" }, (from x in entry.History.TakeLast(12).Reverse()
					select ((IReadOnlyList<string>, CheckStatus?))(new string[1] { x.Describe() }, null)).ToArray());
			}
			NvmeHealth nvme = smart.Nvme;
			if ((object)nvme != null)
			{
				string[] headers = new string[2] { "Indicateur NVMe", "Valeur" };
				(IReadOnlyList<string>, CheckStatus?)[] array2 = new (IReadOnlyList<string>, CheckStatus?)[7];
				(string[], CheckStatus?) tuple = (nvme.Has("critical_warning") ? (new string[2]
				{
					"Avertissement critique",
					(nvme.CriticalWarning == 0) ? "Aucun" : SmartEvaluator.DescribeCriticalWarning(nvme.CriticalWarning)
				}, (nvme.CriticalWarning != 0) ? CheckStatus.Probleme : CheckStatus.Ok) : (new string[2] { "Avertissement critique", "Non disponible" }, (CheckStatus)null));
				array2[0] = (tuple.Item1, tuple.Item2);
				tuple = ((nvme.Has("available_spare") && nvme.Has("available_spare_threshold")) ? (new string[2]
				{
					"Réserve disponible",
					$"{nvme.AvailableSpare} % (seuil {nvme.SpareThreshold} %)"
				}, (nvme.AvailableSpare < nvme.SpareThreshold) ? CheckStatus.Probleme : CheckStatus.Ok) : (new string[2] { "Réserve disponible", "Non disponible" }, (CheckStatus)null));
				array2[1] = (tuple.Item1, tuple.Item2);
				tuple = (nvme.Has("percentage_used") ? (new string[2]
				{
					"Usure (durée de vie prévue consommée)",
					$"{nvme.PercentageUsed} %"
				}, (nvme.PercentageUsed >= 90) ? CheckStatus.Attention : CheckStatus.Ok) : (new string[2] { "Usure (durée de vie prévue consommée)", "Non disponible" }, (CheckStatus)null));
				array2[2] = (tuple.Item1, tuple.Item2);
				tuple = (nvme.Has("media_errors") ? (new string[2]
				{
					"Erreurs de données",
					nvme.MediaErrors.ToString("N0", Fr)
				}, (nvme.MediaErrors > 0) ? CheckStatus.Attention : CheckStatus.Ok) : (new string[2] { "Erreurs de données", "Non disponible" }, (CheckStatus)null));
				array2[3] = (tuple.Item1, tuple.Item2);
				tuple = ((string[], CheckStatus?))(nvme.Has("unsafe_shutdowns") ? (new string[2]
				{
					"Arrêts brutaux",
					nvme.UnsafeShutdowns.ToString("N0", Fr)
				}, null) : (new string[2] { "Arrêts brutaux", "Non disponible" }, null));
				array2[4] = (tuple.Item1, tuple.Item2);
				tuple = ((string[], CheckStatus?))(nvme.Has("data_units_read") ? (new string[2]
				{
					"Données lues",
					nvme.TerabytesRead.ToString("0.0", Fr) + " To"
				}, null) : (new string[2] { "Données lues", "Non disponible" }, null));
				array2[5] = (tuple.Item1, tuple.Item2);
				tuple = ((string[], CheckStatus?))(nvme.Has("data_units_written") ? (new string[2]
				{
					"Données écrites",
					nvme.TerabytesWritten.ToString("0.0", Fr) + " To"
				}, null) : (new string[2] { "Données écrites", "Non disponible" }, null));
				array2[6] = (tuple.Item1, tuple.Item2);
				html.Table(headers, array2);
			}
			if (smart.Attributes.Count > 0)
			{
				html.Table(new string[6] { "N°", "Attribut", "Valeur", "Pire", "Seuil", "Brut" }, smart.Attributes.Select((SmartAttribute a) => ((IReadOnlyList<string>, CheckStatus?))(new string[6]
				{
					a.Id.ToString(CultureInfo.InvariantCulture),
					a.FrenchName,
					a.Value.ToString(CultureInfo.InvariantCulture),
					a.Worst.ToString(CultureInfo.InvariantCulture),
					a.Threshold.ToString(CultureInfo.InvariantCulture),
					a.RawText
				}, AttributeStatus(a))));
			}
		}
	}

	private static CheckStatus? AttributeStatus(SmartAttribute a)
	{
		if (a.BelowThreshold)
		{
			return CheckStatus.Probleme;
		}
		int id = a.Id;
		bool flag = ((id == 5 || (uint)(id - 197) <= 1u) ? true : false);
		if (flag && a.Raw > 0)
		{
			return CheckStatus.Attention;
		}
		return null;
	}

	public static CheckStatus ToStatus(DiskHealth h)
	{
		return h switch
		{
			DiskHealth.Bon => CheckStatus.Ok, 
			DiskHealth.Prudence => CheckStatus.Attention, 
			DiskHealth.Mauvais => CheckStatus.Probleme, 
			_ => CheckStatus.Info, 
		};
	}

	public static async Task<ActionResult> RunSurface(ActionContext ctx, ScanMode mode)
	{
		int? diskNumber = ctx.Inputs.DiskNumber;
		if (diskNumber.HasValue)
		{
			int n = diskNumber.GetValueOrDefault();
			if (n >= 0)
			{
				ctx.Step("Lecture de la liste des disques");
				List<DiskInfo> disks = await RecoveryActions.ReadDisks(ctx).ConfigureAwait(continueOnCapturedContext: false);
				DiskInfo disk = disks.FirstOrDefault((DiskInfo d) => d.Number == n);
				if (disk == null)
				{
					return ActionResult.Failed($"Le disque {n} est introuvable.");
				}
				long length = ((disk.SizeBytes > 0) ? disk.SizeBytes : ((long)(disk.SizeGb * 1000000000.0)));
				if (length < 1048576)
				{
					return ActionResult.Failed($"Taille du disque {n} inconnue : analyse impossible.");
				}
				ctx.Step(((mode == ScanMode.Rapide) ? "Analyse rapide" : "Analyse complète") + " du " + disk.Describe() + " (lecture seule)", 0.0);
				ScanResult result;
				try
				{
					IBlockReader reader = OpenDisk(n, length);
					try
					{
						Progress<ScanProgress> progress = new Progress<ScanProgress>((ScanProgress p) =>
						{
							ctx.Progress?.Report(new ProgressInfo($"Lecture du disque {n} · {(double)p.BytesRead / 1000000000.0:0.0} Go · {p.Errors} erreur(s) · {p.CurrentMBps:0} Mo/s", p.Percent));
						});
						result = await Task.Run(() => SurfaceScanner.Run(reader, mode, progress, ctx.Token)).ConfigureAwait(continueOnCapturedContext: false);
					}
					finally
					{
						if (reader != null)
						{
							reader.Dispose();
						}
					}
				}
				catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
				{
					return ActionResult.Failed($"Impossible d'ouvrir le disque {n} en lecture : {ex.Message}");
				}
				foreach (long item in result.ErrorOffsets.Take(20))
				{
					ctx.Warn($"Zone illisible à {(double)item / 1000000000.0:0.000} Go (secteur {item / 512:N0}).");
				}
				if (result.ErrorOffsets.Count > 20)
				{
					ctx.Warn($"… et {result.ErrorOffsets.Count - 20} autre(s) zone(s) illisible(s).");
				}
				string path = null;
				try
				{
					DateTime now = ctx.Now();
					List<DiskHealthEntry> smart = new List<DiskHealthEntry>();
					try
					{
						smart = (await ReadHealth(ctx, disks).ConfigureAwait(continueOnCapturedContext: false)).Where((DiskHealthEntry e) =>
						{
							DiskInfo? disk2 = e.Disk;
							return disk2 != null && disk2.Number == n;
						}).ToList();
					}
					catch (OperationCanceledException)
					{
					}
					HtmlReport htmlReport = new HtmlReport((mode == ScanMode.Rapide) ? "Analyse de surface rapide" : "Analyse de surface complète", $"{disk.Describe()} · {ctx.MachineName} · technicien : {ctx.Technician}", ctx.Settings.Brand.Company);
					htmlReport.Checks(new CheckItem[1]
					{
						new CheckItem("Surface", "Résultat : " + SmartEvaluator.Label(result.Verdict), ToStatus(result.Verdict), result.Summary)
					});
					htmlReport.SurfaceMap(result.Zones);
					htmlReport.KeyValues(new (string, string)[8]
					{
						("Données lues", $"{(double)result.BytesRead / 1000000000.0:0.0} Go sur {(double)length / 1000000000.0:0.0} Go ({result.CoveragePercent:0.#} %)"),
						("Blocs lus", $"{result.BlocksRead:N0} de 1 Mo"),
						("Zones illisibles", result.Errors.ToString("N0", Fr)),
						("Zones lentes (> 200 ms)", result.SlowBlocks.ToString("N0", Fr)),
						("Zones très lentes (> 1 s)", result.VerySlowBlocks.ToString("N0", Fr)),
						("Temps de lecture maximal", $"{result.MaxLatencyMs:0} ms"),
						("Débit moyen", $"{result.AverageMBps:0} Mo/s"),
						("Durée", result.Duration.ToString("hh\\:mm\\:ss"))
					});
					htmlReport.Table(new string[2] { "Temps de lecture d'un bloc", "Nombre de blocs" }, new (IReadOnlyList<string>, CheckStatus?)[5]
					{
						(new string[2]
						{
							"moins de 10 ms",
							result.LatencyBuckets[0].ToString("N0", Fr)
						}, null),
						(new string[2]
						{
							"10 à 50 ms",
							result.LatencyBuckets[1].ToString("N0", Fr)
						}, null),
						(new string[2]
						{
							"50 à 200 ms",
							result.LatencyBuckets[2].ToString("N0", Fr)
						}, null),
						(new string[2]
						{
							"200 ms à 1 s",
							result.LatencyBuckets[3].ToString("N0", Fr)
						}, (result.LatencyBuckets[3] > 0) ? new CheckStatus?(CheckStatus.Attention) : ((CheckStatus?)null)),
						(new string[2]
						{
							"plus d'1 s",
							result.LatencyBuckets[4].ToString("N0", Fr)
						}, (result.LatencyBuckets[4] > 0) ? new CheckStatus?(CheckStatus.Probleme) : ((CheckStatus?)null))
					});
					if (result.ErrorOffsets.Count > 0)
					{
						htmlReport.Table(new string[2] { "Zone illisible (position)", "Secteur" }, from o in result.ErrorOffsets.Take(200)
							select ((IReadOnlyList<string>, CheckStatus?))(new string[2]
							{
								$"{(double)o / 1000000000.0:0.000} Go",
								(o / 512).ToString("N0", Fr)
							}, CheckStatus.Probleme));
					}
					if (smart.Count > 0)
					{
						AppendSmart(htmlReport, smart);
					}
					path = htmlReport.Save(Path.Combine(ctx.Paths.ReportFolder(ctx.MachineName, now), $"Surface_disque{n}_{((mode == ScanMode.Rapide) ? "rapide" : "complete")}_{now:HHmm}.html"), now);
					ctx.Info("Rapport : " + path);
				}
				catch (Exception ex3) when ((ex3 is IOException || ex3 is UnauthorizedAccessException) ? true : false)
				{
					ctx.Warn("Rapport non enregistré : " + ex3.Message);
				}
				ActionStatus status;
				if (result.Cancelled)
				{
					status = ActionStatus.Annule;
				}
				else
				{
					DiskHealth verdict = result.Verdict;
					bool flag = (uint)(verdict - 2) <= 1u;
					status = (flag ? ActionStatus.ReussiAvecAvertissements : ActionStatus.Reussi);
				}
				return new ActionResult(status, result.Summary)
				{
					Data = result,
					OutputPath = path
				};
			}
		}
		return ActionResult.Failed("Aucun disque sélectionné.");
	}

	public static string? ValidateRescue(string? source, string? destination)
	{
		if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(destination))
		{
			return "Choisissez le dossier à sauver et la destination.";
		}
		string fullPath;
		string fullPath2;
		try
		{
			fullPath = Path.GetFullPath(source);
			fullPath2 = Path.GetFullPath(destination);
		}
		catch (Exception ex) when ((ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException) ? true : false)
		{
			return "Chemin invalide.";
		}
		if (!Directory.Exists(fullPath))
		{
			return "Le dossier source n'existe pas : " + fullPath;
		}
		string? a = Path.GetPathRoot(fullPath) ?? string.Empty;
		string b = Path.GetPathRoot(fullPath2) ?? string.Empty;
		if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
		{
			return "La destination doit être sur un autre lecteur que la source (ne jamais écrire sur le disque à sauver).";
		}
		return null;
	}

	public static string RescueTarget(string source, string destination, DateTime now)
	{
		string text = Path.GetFullPath(source).TrimEnd(new char[2] { '\\', '/' });
		string text2 = Path.GetFileName(text);
		if (string.IsNullOrEmpty(text2))
		{
			text2 = "Lecteur_" + text.TrimEnd(':');
		}
		return Path.Combine(destination, $"Sauvetage_{FileLogSink.SafeName(text2)}_{now:yyyy-MM-dd_HHmm}");
	}

	public static IReadOnlyList<string> RobocopyArgs(string source, string target, string logFile)
	{
		return new string[17]
		{
			(source.TrimEnd('\\').Length == 2) ? (source.TrimEnd('\\') + "\\") : source.TrimEnd('\\'),
			target,
			"/E",
			"/COPY:DAT",
			"/DCOPY:T",
			"/R:1",
			"/W:1",
			"/XJ",
			"/B",
			"/NP",
			"/NDL",
			"/NFL",
			"/TEE",
			"/XD",
			"$RECYCLE.BIN",
			"System Volume Information",
			"/UNILOG:" + logFile
		};
	}

	public static async Task<ActionResult> RunRescue(ActionContext ctx)
	{
		string text = ValidateRescue(ctx.Inputs.SourceFolder, ctx.Inputs.DestinationFolder);
		if (text != null)
		{
			return ActionResult.Failed(text);
		}
		DateTime dateTime = ctx.Now();
		string target = RescueTarget(ctx.Inputs.SourceFolder, ctx.Inputs.DestinationFolder, dateTime);
		string log = Path.Combine(ctx.Paths.ReportFolder(ctx.MachineName, dateTime), $"Sauvetage_{dateTime:HHmm}.log");
		ctx.Step("Copie de " + ctx.Inputs.SourceFolder + " vers " + target);
		ProcessOutcome processOutcome = await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("robocopy.exe"), RobocopyArgs(ctx.Inputs.SourceFolder, target, log))
		{
			Timeout = TimeSpan.FromHours(48)
		}).ConfigureAwait(continueOnCapturedContext: false);
		if (processOutcome.Simulated)
		{
			return ActionResult.Ok("Sauvetage : simulé.");
		}
		if (processOutcome.TimedOut)
		{
			return ActionResult.Failed("Sauvetage interrompu (délai dépassé).");
		}
		ActionResult actionResult = ExitCodes.Robocopy(processOutcome.ExitCode) switch
		{
			RobocopyOutcome.Success => ActionResult.Ok("Données copiées dans " + target + "."), 
			RobocopyOutcome.NothingToCopy => ActionResult.Warning("Aucun fichier à copier."), 
			RobocopyOutcome.Partial => ActionResult.Warning($"Copie terminée avec des fichiers illisibles ou refusés (voir {Path.GetFileName(log)}). Les fichiers lisibles sont dans {target}."), 
			_ => ActionResult.Failed($"Échec de la copie (code {processOutcome.ExitCode}). Voir le journal {Path.GetFileName(log)}."), 
		};
		return actionResult with
		{
			OutputPath = (Directory.Exists(target) ? target : null)
		};
	}
}
