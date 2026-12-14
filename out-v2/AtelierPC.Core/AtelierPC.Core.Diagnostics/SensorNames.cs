using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Text.RegularExpressions.Generated;

namespace AtelierPC.Core.Diagnostics;

public static class SensorNames
{
	private static readonly Dictionary<string, string> Exact = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["CPU Package"] = "Processeur (boîtier)",
		["CPU Total"] = "Processeur (total)",
		["CPU Core Max"] = "Cœur le plus sollicité",
		["Core Max"] = "Cœur le plus chaud",
		["Core Average"] = "Moyenne des cœurs",
		["CPU Cores"] = "Cœurs du processeur",
		["CPU Memory"] = "Mémoire du processeur",
		["CPU Graphics"] = "Graphique intégré",
		["CPU System Agent"] = "Agent système",
		["CPU CCD Average"] = "Moyenne des CCD",
		["Core (Tctl/Tdie)"] = "Cœur (Tctl/Tdie)",
		["Bus Speed"] = "Fréquence du bus",
		["GPU Core"] = "GPU (cœur)",
		["GPU Memory"] = "Mémoire graphique",
		["GPU Hot Spot"] = "GPU (point chaud)",
		["GPU Memory Junction"] = "Mémoire graphique (jonction)",
		["GPU Memory Used"] = "Mémoire graphique utilisée",
		["GPU Memory Free"] = "Mémoire graphique libre",
		["GPU Memory Total"] = "Mémoire graphique totale",
		["GPU Memory Controller"] = "Contrôleur de mémoire graphique",
		["GPU Video Engine"] = "Moteur vidéo",
		["GPU Bus"] = "Bus du GPU",
		["GPU Power"] = "Puissance du GPU",
		["GPU Package"] = "GPU (boîtier)",
		["GPU Fan"] = "Ventilateur du GPU",
		["D3D 3D"] = "Direct3D 3D",
		["D3D Video Decode"] = "Décodage vidéo",
		["D3D Video Encode"] = "Encodage vidéo",
		["D3D Copy"] = "Copie Direct3D",
		["D3D Shared Memory Used"] = "Mémoire partagée utilisée",
		["D3D Dedicated Memory Used"] = "Mémoire dédiée utilisée",
		["Memory"] = "Mémoire",
		["Memory Used"] = "Mémoire utilisée",
		["Memory Available"] = "Mémoire disponible",
		["Virtual Memory"] = "Mémoire virtuelle",
		["Virtual Memory Used"] = "Mémoire virtuelle utilisée",
		["Virtual Memory Available"] = "Mémoire virtuelle disponible",
		["Charge Level"] = "Niveau de charge",
		["Degradation Level"] = "Usure",
		["Designed Capacity"] = "Capacité d'origine",
		["Fully-Charged Capacity"] = "Capacité à pleine charge",
		["Remaining Capacity"] = "Capacité restante",
		["Charge/Discharge Rate"] = "Charge / décharge",
		["Charge Rate"] = "Vitesse de charge",
		["Discharge Rate"] = "Vitesse de décharge",
		["Charge Current"] = "Courant de charge",
		["Discharge Current"] = "Courant de décharge",
		["Voltage"] = "Tension",
		["Vcore"] = "Tension du cœur (Vcore)",
		["CPU VCore"] = "Tension du cœur (Vcore)",
		["Package"] = "Boîtier",
		["Cores"] = "Cœurs",
		["Graphics"] = "Graphique",
		["Total"] = "Total",
		["System"] = "Système",
		["Motherboard"] = "Carte mère",
		["Chipset"] = "Chipset"
	};

	[GeneratedRegex("^(?:CPU )?Core #(\\d+)(.*)$", RegexOptions.IgnoreCase)]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
	private static Regex CoreNumber()
	{
		return _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__CoreNumber_1.Instance;
	}

	[GeneratedRegex("^(Fan|Temperature|Voltage|Control|Pump) #(\\d+)$", RegexOptions.IgnoreCase)]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
	private static Regex Numbered()
	{
		return _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Numbered_2.Instance;
	}

	[GeneratedRegex("^CCD ?(\\d+)(.*)$", RegexOptions.IgnoreCase)]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
	private static Regex Ccd()
	{
		return _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Ccd_3.Instance;
	}

	public static string French(string name)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			return name;
		}
		name = name.Trim();
		if (Exact.TryGetValue(name, out string value))
		{
			return value;
		}
		Match match = CoreNumber().Match(name);
		if (match.Success)
		{
			return "Cœur " + match.Groups[1].Value + Suffix(match.Groups[2].Value);
		}
		match = Numbered().Match(name);
		if (match.Success)
		{
			return match.Groups[1].Value.ToLowerInvariant() switch
			{
				"fan" => "Ventilateur", 
				"temperature" => "Température", 
				"voltage" => "Tension", 
				"control" => "Commande du ventilateur", 
				_ => "Pompe", 
			} + " " + match.Groups[2].Value;
		}
		match = Ccd().Match(name);
		if (match.Success)
		{
			return "CCD " + match.Groups[1].Value + Suffix(match.Groups[2].Value);
		}
		return name;
	}

	private static string Suffix(string rest)
	{
		rest = rest.Trim();
		if (rest.Length == 0)
		{
			return string.Empty;
		}
		return rest.ToLowerInvariant() switch
		{
			"distance to tjmax" => " (marge avant TjMax)", 
			"(smt)" => " (fil logique)", 
			"thread #1" => " (fil 1)", 
			"thread #2" => " (fil 2)", 
			"(tdie)" => " (Tdie)", 
			"(tctl)" => " (Tctl)", 
			_ => " " + rest, 
		};
	}
}
