using System;
using System.IO;
using System.Text;

namespace AtelierPC.Core.Logging;

public sealed class FileLogSink : ILogSink
{
	private readonly object _gate = new object();

	public string FilePath { get; }

	public FileLogSink(string directory, string machineName, DateTime day)
	{
		Directory.CreateDirectory(directory);
		FilePath = Path.Combine(directory, FileNameFor(machineName, day));
	}

	public static string FileNameFor(string machineName, DateTime day)
	{
		return $"{day:yyyy-MM-dd}_{SafeName(machineName)}.log";
	}

	public static string SafeName(string s)
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (char c in s)
		{
			StringBuilder stringBuilder2 = stringBuilder;
			bool flag = char.IsLetterOrDigit(c);
			if (!flag)
			{
				bool flag2 = ((c == '-' || c == '_') ? true : false);
				flag = flag2;
			}
			stringBuilder2.Append(flag ? c : '_');
		}
		if (stringBuilder.Length != 0)
		{
			return stringBuilder.ToString();
		}
		return "PC";
	}

	public void Write(LogEntry entry)
	{
		lock (_gate)
		{
			try
			{
				File.AppendAllText(FilePath, entry.ToFileLine() + Environment.NewLine, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			}
			catch (IOException)
			{
			}
			catch (UnauthorizedAccessException)
			{
			}
		}
	}
}
