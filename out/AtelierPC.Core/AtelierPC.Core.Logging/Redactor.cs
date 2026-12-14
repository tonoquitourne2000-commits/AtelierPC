using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Text.RegularExpressions.Generated;

namespace AtelierPC.Core.Logging;

public static class Redactor
{
	private static readonly object Gate = new object();

	private static readonly List<string> Secrets = new List<string>();

	public const string Mask = "*****";

	[GeneratedRegex("\\b[A-Za-z0-9]{5}(?:-[A-Za-z0-9]{5}){4}\\b")]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.13.2411")]
	private static Regex ProductKeyRegex()
	{
		return _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__ProductKeyRegex_11.Instance;
	}

	[GeneratedRegex("\\b\\d{6}(?:-\\d{6}){7}\\b")]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.13.2411")]
	private static Regex RecoveryPasswordRegex()
	{
		return _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__RecoveryPasswordRegex_12.Instance;
	}

	public static void RegisterSecret(string secret)
	{
		if (string.IsNullOrWhiteSpace(secret) || secret.Length < 6)
		{
			return;
		}
		lock (Gate)
		{
			Secrets.Add(secret);
			string text = secret.Replace("-", string.Empty);
			if (text != secret && text.Length >= 6)
			{
				Secrets.Add(text);
			}
		}
	}

	public static void ForgetSecret(string secret)
	{
		lock (Gate)
		{
			Secrets.Remove(secret);
			Secrets.Remove(secret.Replace("-", string.Empty));
		}
	}

	public static string Apply(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return text;
		}
		string text2 = text;
		lock (Gate)
		{
			foreach (string secret in Secrets)
			{
				text2 = text2.Replace(secret, "*****", StringComparison.OrdinalIgnoreCase);
			}
		}
		text2 = ProductKeyRegex().Replace(text2, "*****");
		return RecoveryPasswordRegex().Replace(text2, "*****");
	}
}
