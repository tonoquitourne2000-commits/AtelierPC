using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Text.RegularExpressions.Generated;

namespace AtelierPC.Core.Execution;

public sealed class OutputCleaner
{
	private string? _last;

	[GeneratedRegex("\\x1B\\[[0-9;?]*[A-Za-z]")]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
	private static Regex AnsiRegex()
	{
		return _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__AnsiRegex_5.Instance;
	}

	[GeneratedRegex("[▀-▟]+")]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
	private static Regex BlockRegex()
	{
		return _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__BlockRegex_6.Instance;
	}

	[GeneratedRegex("^[\\s\\-\\\\|/]*$")]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
	private static Regex SpinnerOnlyRegex()
	{
		return _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__SpinnerOnlyRegex_7.Instance;
	}

	[GeneratedRegex("^[\\d.,]+\\s*[KMGT]?i?[Bo]\\s*/\\s*[\\d.,]+\\s*[KMGT]?i?[Bo]$", RegexOptions.IgnoreCase)]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
	private static Regex SizeProgressRegex()
	{
		return _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__SizeProgressRegex_8.Instance;
	}

	public IEnumerable<string> Clean(string raw)
	{
		string input = raw;
		if (raw.LastIndexOf('\r') >= 0)
		{
			string[] array = raw.Split('\r', StringSplitOptions.RemoveEmptyEntries);
			input = ((array.Length != 0) ? array[^1] : string.Empty);
		}
		string input2 = AnsiRegex().Replace(input, string.Empty);
		input2 = BlockRegex().Replace(input2, " ");
		input2 = input2.Replace("\0", string.Empty).TrimEnd();
		input2 = CollapseSpaces(input2.Trim());
		if (input2.Length != 0 && !SpinnerOnlyRegex().IsMatch(input2) && !SizeProgressRegex().IsMatch(input2) && !(input2 == _last))
		{
			_last = input2;
			yield return input2;
		}
	}

	private static string CollapseSpaces(string s)
	{
		if (!s.Contains("   "))
		{
			return s;
		}
		return Regex.Replace(s, " {3,}", "  ");
	}
}
