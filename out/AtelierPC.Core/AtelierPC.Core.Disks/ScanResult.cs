using System;
using System.Collections.Generic;

namespace AtelierPC.Core.Disks;

public sealed class ScanResult
{
	public ScanMode Mode { get; init; }

	public long DiskBytes { get; init; }

	public int BlockSize { get; init; }

	public int BlocksPlanned { get; init; }

	public byte[] Zones { get; } = new byte[256];

	public int BlocksRead { get; set; }

	public long BytesRead { get; set; }

	public List<long> ErrorOffsets { get; } = new List<long>();

	public int Errors { get; set; }

	public int SlowBlocks { get; set; }

	public int VerySlowBlocks { get; set; }

	public int[] LatencyBuckets { get; } = new int[5];

	public double MaxLatencyMs { get; set; }

	public TimeSpan Duration { get; set; }

	public bool Cancelled { get; set; }

	public bool AbortedTooManyErrors { get; set; }

	public double AverageMBps
	{
		get
		{
			if (!(Duration.TotalSeconds > 0.0))
			{
				return 0.0;
			}
			return (double)BytesRead / 1000000.0 / Duration.TotalSeconds;
		}
	}

	public double CoveragePercent
	{
		get
		{
			if (DiskBytes <= 0)
			{
				return 0.0;
			}
			return Math.Min(100.0, (double)BytesRead * 100.0 / (double)DiskBytes);
		}
	}

	public DiskHealth Verdict
	{
		get
		{
			if (Errors <= 0)
			{
				if (!Cancelled)
				{
					if (VerySlowBlocks <= 0 && SlowBlocks <= Math.Max(5, BlocksRead / 200))
					{
						if (BlocksRead <= 0)
						{
							return DiskHealth.Inconnu;
						}
						return DiskHealth.Bon;
					}
					return DiskHealth.Prudence;
				}
				return DiskHealth.Inconnu;
			}
			return DiskHealth.Mauvais;
		}
	}

	public string Summary
	{
		get
		{
			string value = ((Mode == ScanMode.Rapide) ? "Analyse rapide" : "Analyse complète");
			string text = $"{value} : {(double)BytesRead / 1000000000.0:0.0} Go lus ({CoveragePercent:0.#} % du disque) à {AverageMBps:0} Mo/s";
			if (Cancelled)
			{
				text += " — interrompue";
			}
			if (AbortedTooManyErrors)
			{
				text += " — arrêtée (trop d'erreurs)";
			}
			if (Errors <= 0)
			{
				if (!Cancelled)
				{
					if (VerySlowBlocks <= 0)
					{
						if (SlowBlocks <= 0)
						{
							return text + ". Aucune erreur de lecture.";
						}
						return $"{text}. Aucune erreur, {SlowBlocks} zone(s) lente(s).";
					}
					return $"{text}. {VerySlowBlocks} zone(s) très lente(s) (plus d'1 s) : surface fragile, sauvegarder rapidement.";
				}
				return text + ". Couverture incomplète.";
			}
			return $"{text}. {Errors} zone(s) ILLISIBLE(S) : le disque se dégrade, cloner les données avant toute autre opération.";
		}
	}
}
