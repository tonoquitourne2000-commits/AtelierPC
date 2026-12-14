using System;
using System.Collections.Generic;

namespace AtelierPC.Core.Diagnostics;

public sealed class ScoreCategory
{
	public string Name { get; set; } = string.Empty;

	public double Points { get; set; }

	public double Max { get; set; }

	public List<string> Details { get; set; } = new List<string>();

	public int Percent
	{
		get
		{
			if (!(Max > 0.0))
			{
				return 0;
			}
			return (int)Math.Round(Points * 100.0 / Max);
		}
	}
}
