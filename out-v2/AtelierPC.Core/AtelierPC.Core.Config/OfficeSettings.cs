using System.Collections.Generic;

namespace AtelierPC.Core.Config;

public sealed class OfficeSettings
{
	public string SetupPath { get; set; } = "OfficeODT\\setup.exe";

	public string Architecture { get; set; } = "64";

	public string Language { get; set; } = "fr-fr";

	public List<OfficeProduct> Products { get; set; } = new List<OfficeProduct>();
}
