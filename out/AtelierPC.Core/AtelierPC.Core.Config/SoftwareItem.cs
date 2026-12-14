namespace AtelierPC.Core.Config;

public sealed class SoftwareItem
{
	public string Name { get; set; } = string.Empty;

	public string WingetId { get; set; } = string.Empty;

	public bool Default { get; set; } = true;
}
