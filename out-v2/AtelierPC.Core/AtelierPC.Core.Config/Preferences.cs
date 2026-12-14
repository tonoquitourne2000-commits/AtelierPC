using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace AtelierPC.Core.Config;

public sealed class Preferences
{
	public ThemeChoice Theme { get; set; }

	public bool Simulation { get; set; }

	public List<string> Technicians { get; set; } = new List<string>();

	public string? LastTechnician { get; set; }

	public void Normalize()
	{
		if (Technicians == null)
		{
			List<string> list = (Technicians = new List<string>());
		}
		Technicians = (from n in Technicians.Select(CleanName)
			where n.Length > 0
			select n).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		if (LastTechnician != null && !Technicians.Contains(LastTechnician, StringComparer.OrdinalIgnoreCase))
		{
			LastTechnician = null;
		}
	}

	public static string CleanName(string? name)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			return string.Empty;
		}
		StringBuilder stringBuilder = new StringBuilder();
		string text = name.Trim();
		foreach (char c in text)
		{
			if (!char.IsControl(c) && c != '|')
			{
				stringBuilder.Append(c);
			}
		}
		string text2 = stringBuilder.ToString().Trim();
		if (text2.Length <= 40)
		{
			return text2;
		}
		return text2.Substring(0, 40);
	}
}
