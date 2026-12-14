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
		string text = line.Substring(2);
		int num = text.IndexOf('|');
		string obj = ((num < 0) ? text : text.Substring(0, num));
		string text2 = ((num < 0) ? string.Empty : text.Substring(num + 1));
		switch (obj.ToUpperInvariant())
		{
		case "STEP":
			return new Step(text2);
		case "WARN":
			return new Warning(text2);
		case "ERROR":
			return new Error(text2);
		case "JSON":
			return new Json(text2);
		case "PROGRESS":
		{
			string[] array2 = text2.Split('|', 2);
			if (!double.TryParse(array2[0].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
			{
				return new Plain(line);
			}
			return new Progress(Math.Clamp(result, 0.0, 100.0), (array2.Length > 1 && array2[1].Length > 0) ? array2[1] : null);
		}
		case "RESULT":
		{
			string[] array = text2.Split('|', 3);
			if (array.Length < 3)
			{
				return new Plain(line);
			}
			string text3 = array[0].ToUpperInvariant();
			bool flag;
			switch (text3)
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
			return new Result(text3, array[1].Equals("REBOOT", StringComparison.OrdinalIgnoreCase), array[2]);
		}
		default:
			return new Plain(line);
		}
	}
}
