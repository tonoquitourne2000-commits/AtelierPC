namespace AtelierPC.Core.State;

public static class SanPolicyNames
{
	public static string Describe(uint? value)
	{
		return value switch
		{
			null => "Par défaut (OnlineAll)", 
			1u => "OnlineAll", 
			2u => "OfflineShared", 
			3u => "OfflineAll", 
			4u => "OfflineInternal", 
			_ => $"Inconnue ({value})", 
		};
	}

	public static string DiskpartArgument(uint? value)
	{
		return value switch
		{
			2u => "offlineshared", 
			3u => "offlineall", 
			_ => "onlineall", 
		};
	}
}
