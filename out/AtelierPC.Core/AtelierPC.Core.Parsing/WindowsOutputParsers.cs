using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Text.RegularExpressions.Generated;

namespace AtelierPC.Core.Parsing;

public static class WindowsOutputParsers
{
	[GeneratedRegex("^\\s*(?<name>.+?)\\s{2,}(?<type>REG_[A-Z_]+)\\s{2,}(?<value>.*)$", RegexOptions.Multiline)]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.13.2411")]
	private static Regex RegValueRegex()
	{
		return _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__RegValueRegex_13.Instance;
	}

	public static uint? ParseRegDword(string output, string valueName)
	{
		foreach (Match item in RegValueRegex().Matches(output))
		{
			if (string.Equals(item.Groups["name"].Value.Trim(), valueName, StringComparison.OrdinalIgnoreCase))
			{
				if (item.Groups["type"].Value != "REG_DWORD")
				{
					return null;
				}
				string text = item.Groups["value"].Value.Trim();
				if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && uint.TryParse(text.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var result))
				{
					return result;
				}
				return null;
			}
		}
		return null;
	}

	public static string? ParseRegString(string output, string valueName)
	{
		foreach (Match item in RegValueRegex().Matches(output))
		{
			if (string.Equals(item.Groups["name"].Value.Trim(), valueName, StringComparison.OrdinalIgnoreCase))
			{
				string value = item.Groups["type"].Value;
				bool flag = ((value == "REG_SZ" || value == "REG_EXPAND_SZ") ? true : false);
				return flag ? item.Groups["value"].Value.TrimEnd() : null;
			}
		}
		return null;
	}

	[GeneratedRegex("(?<fs>NTFS|ReFS)?\\s*DisableDeleteNotify\\s*=\\s*(?<v>\\d)", RegexOptions.IgnoreCase)]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.13.2411")]
	private static Regex TrimRegex()
	{
		return _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__TrimRegex_14.Instance;
	}

	public static (bool? NtfsDisabled, bool? RefsDisabled) ParseTrim(string output)
	{
		bool? item = null;
		bool? item2 = null;
		foreach (Match item3 in TrimRegex().Matches(output))
		{
			bool value = item3.Groups["v"].Value == "1";
			if (item3.Groups["fs"].Value.Equals("ReFS", StringComparison.OrdinalIgnoreCase))
			{
				item2 = value;
			}
			else
			{
				item = value;
			}
		}
		return (NtfsDisabled: item, RefsDisabled: item2);
	}

	[GeneratedRegex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.13.2411")]
	private static Regex GuidRegex()
	{
		return _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__GuidRegex_15.Instance;
	}

	public static Guid? ParseActiveScheme(string output)
	{
		Match match = GuidRegex().Match(output);
		if (!match.Success || !Guid.TryParse(match.Value, out var result))
		{
			return null;
		}
		return result;
	}

	[GeneratedRegex(":\\s*0x(?<v>[0-9a-fA-F]{8})\\s*$", RegexOptions.Multiline)]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.13.2411")]
	private static Regex HexIndexRegex()
	{
		return _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__HexIndexRegex_16.Instance;
	}

	public static (uint Ac, uint Dc)? ParseAcDcIndices(string output)
	{
		List<uint> list = (from m in HexIndexRegex().Matches(output)
			select uint.Parse(m.Groups["v"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToList();
		if (list.Count < 2)
		{
			return null;
		}
		return (list[list.Count - 2], list[list.Count - 1]);
	}

	[GeneratedRegex("\\b(?<n>\\d)\\s+(?<s>STOPPED|START_PENDING|STOP_PENDING|RUNNING|CONTINUE_PENDING|PAUSE_PENDING|PAUSED)\\b")]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.13.2411")]
	private static Regex ServiceStateRegex()
	{
		return _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__ServiceStateRegex_17.Instance;
	}

	public static bool? ParseServiceRunning(string output)
	{
		Match match = ServiceStateRegex().Match(output);
		if (!match.Success)
		{
			return null;
		}
		switch (match.Groups["s"].Value)
		{
		case "RUNNING":
		case "START_PENDING":
		case "CONTINUE_PENDING":
			return true;
		case "STOPPED":
		case "STOP_PENDING":
			return false;
		default:
			return null;
		}
	}

	[GeneratedRegex("^\\s*bootmenupolicy\\s+(?<v>\\w+)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.13.2411")]
	private static Regex BootMenuRegex()
	{
		return _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__BootMenuRegex_18.Instance;
	}

	public static string ParseBootMenuPolicy(string output)
	{
		Match match = BootMenuRegex().Match(output);
		if (!match.Success)
		{
			return "Standard";
		}
		return match.Groups["v"].Value;
	}
}
