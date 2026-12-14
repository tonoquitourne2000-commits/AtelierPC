namespace AtelierPC.Core.Diagnostics;

public sealed class DeviceError
{
	public string Name { get; set; } = string.Empty;

	public int Code { get; set; }

	public string Meaning => Code switch
	{
		1 => "pas configuré correctement", 
		3 => "pilote endommagé ou mémoire insuffisante", 
		10 => "ne peut pas démarrer", 
		12 => "ressources insuffisantes", 
		14 => "redémarrage nécessaire", 
		18 => "pilote à réinstaller", 
		19 => "configuration du Registre endommagée", 
		24 => "absent ou mal installé", 
		28 => "pilote non installé", 
		31 => "pilote ne fonctionne pas correctement", 
		39 => "pilote endommagé ou manquant", 
		43 => "arrêté après avoir signalé un problème", 
		48 => "pilote bloqué (incompatible)", 
		52 => "signature du pilote non vérifiée", 
		_ => $"erreur {Code}", 
	};
}
