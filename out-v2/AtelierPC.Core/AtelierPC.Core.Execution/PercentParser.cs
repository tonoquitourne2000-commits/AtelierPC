using System.CodeDom.Compiler;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Text.RegularExpressions.Generated;

namespace AtelierPC.Core.Execution;

public static class PercentParser
{
	[GeneratedRegex("(\\d{1,3}(?:[.,]\\d+)?)\\s?%")]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
	private static Regex PercentRegex()
	{
		return _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__PercentRegex_9.Instance;
	}

	[GeneratedRegex("\\p{L}{2,}")]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
	private static Regex WordRegex()
	{
		return _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__WordRegex_10.Instance;
	}

	public static bool IsBareProgress(string line)
	{
		if (TryParse(line).HasValue)
		{
			return !WordRegex().IsMatch(line);
		}
		return false;
	}

	public static double? TryParse(string line)
	{
		double? result = null;
		foreach (Match item in PercentRegex().Matches(line))
		{
			if (double.TryParse(item.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var result2) && result2 >= 0.0 && result2 <= 100.0)
			{
				result = result2;
			}
		}
		return result;
	}
}
