using System;
using System.Globalization;

namespace AtelierPC.Core.Parsing;

public abstract record ScriptMessage
{
	public sealed record Step(string Text) : ScriptMessage;

	public sealed record Progress(double Percent, string? Text) : ScriptMessage;

	public sealed record Warning(string Text) : ScriptMessage;

	public sealed record Error(string Text) : ScriptMessage;

	public sealed record Result(string Status, bool Reboot, string Text) : ScriptMessage;

	public sealed record Json(string Payload) : ScriptMessage;

	public sealed record Plain(string Text) : ScriptMessage;

	public static ScriptMessage Parse(string line)
	{
		if (!line.StartsWith("@@", StringComparison.Ordinal))
		{
			return new Plain(line);
		}
		string text = line;
		string text2 = text.Substring(2, text.Length - 2);
		int num = text2.IndexOf('|');
		string obj = ((num < 0) ? text2 : text2.Substring(0, num));
		string text3;
		if (num >= 0)
		{
			text = text2;
			int num2 = num + 1;
			text3 = text.Substring(num2, text.Length - num2);
		}
		else
		{
			text3 = string.Empty;
		}
		string text4 = text3;
		switch (obj.ToUpperInvariant())
		{
		case "STEP":
			return new Step(text4);
		case "WARN":
			return new Warning(text4);
		case "ERROR":
			return new Error(text4);
		case "JSON":
			return new Json(text4);
		case "PROGRESS":
		{
			string[] array2 = text4.Split('|', 2);
			if (!double.TryParse(array2[0].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
			{
				return new Plain(line);
			}
			return new Progress(Math.Clamp(result, 0.0, 100.0), (array2.Length > 1 && array2[1].Length > 0) ? array2[1] : null);
		}
		case "RESULT":
		{
			string[] array = text4.Split('|', 3);
			if (array.Length < 3)
			{
				return new Plain(line);
			}
			string text5 = array[0].ToUpperInvariant();
			bool flag;
			switch (text5)
			{
			case "OK":
			case "WARN":
			case "FAIL":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (!flag)
			{
				return new Plain(line);
			}
			return new Result(text5, array[1].Equals("REBOOT", StringComparison.OrdinalIgnoreCase), array[2]);
		}
		default:
			return new Plain(line);
		}
	}
}
