using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AtelierPC.Core.Execution;

public sealed record ProcessSpec(string FileName, IReadOnlyList<string> Arguments)
{
	public OutputEncoding Encoding { get; init; }

	public string? SecretStdin { get; init; }

	public bool ReadOnly { get; init; }

	public TimeSpan? Timeout { get; init; }

	public bool QuietOutput { get; init; }

	public bool Detached { get; init; }

	public string DisplayCommand
	{
		get
		{
			if (Arguments.Count != 0)
			{
				return Path.GetFileName(FileName) + " " + string.Join(' ', Arguments.Select(Quote));
			}
			return Path.GetFileName(FileName);
		}
	}

	private static string Quote(string a)
	{
		if (a.Length != 0 && !a.Contains(' '))
		{
			return a;
		}
		return "\"" + a + "\"";
	}
}
