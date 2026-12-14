namespace AtelierPC.Core.Diagnostics;

public sealed class AppraiserResult
{
	public string Target { get; set; } = string.Empty;

	public string? UpgEx { get; set; }

	public string? RedReason { get; set; }
}
