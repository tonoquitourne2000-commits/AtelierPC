using System;
using System.Text.Json.Serialization;

namespace AtelierPC.Core.Config;

public sealed class OfficeProduct
{
	public string Label { get; set; } = string.Empty;

	public string ProductId { get; set; } = string.Empty;

	public string Channel { get; set; } = string.Empty;

	public bool? RequiresKey { get; set; }

	[JsonIgnore]
	public bool KeyNeeded => RequiresKey ?? ProductId.EndsWith("Volume", StringComparison.OrdinalIgnoreCase);

	[JsonIgnore]
	public bool IsSubscription => ProductId.StartsWith("O365", StringComparison.OrdinalIgnoreCase);
}
