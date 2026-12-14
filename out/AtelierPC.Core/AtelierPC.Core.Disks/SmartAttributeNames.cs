using System.Collections.Generic;

namespace AtelierPC.Core.Disks;

public static class SmartAttributeNames
{
	private static readonly Dictionary<int, string> Names = new Dictionary<int, string>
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
		[242] = "Volume total lu"
	};

	public static string French(int id, string englishName)
	{
		if (!Names.TryGetValue(id, out string value))
		{
			return englishName.Replace('_', ' ');
		}
		return value;
	}
}
