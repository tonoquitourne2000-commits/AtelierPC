using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using AtelierPC.Core.Model;

namespace AtelierPC.Core.Logging;

public static class LogHistory
{
	public sealed record RecentAction(DateTime Time, string Technician, string Action, ActionStatus Status, string Message);

	public sealed record LogFileInfo(string Path, string FileName, DateTime Day, string Machine, long Size);

	public static IReadOnlyList<LogFileInfo> ListFiles(string logsDir)
	{
		if (!Directory.Exists(logsDir))
		{
			return Array.Empty<LogFileInfo>();
		}
		List<LogFileInfo> list = new List<LogFileInfo>();
		foreach (string item in Directory.EnumerateFiles(logsDir, "*.log"))
		{
			string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(item);
			int num = fileNameWithoutExtension.IndexOf('_');
			if (num == 10 && DateTime.TryParseExact(fileNameWithoutExtension.Substring(0, 10), "yyyy-MM-dd", null, DateTimeStyles.None, out var result))
			{
				long size = 0L;
				try
				{
					size = new FileInfo(item).Length;
				}
				catch
				{
				}
				string? fileName = Path.GetFileName(item);
				DateTime day = result;
				string text = fileNameWithoutExtension;
				int num2 = num + 1;
				list.Add(new LogFileInfo(item, fileName, day, text.Substring(num2, text.Length - num2), size));
			}
		}
		return (from l in list
			orderby l.Day descending, l.Machine
			select l).ToList();
	}

	public static IReadOnlyList<RecentAction> ReadRecent(string logsDir, string machineName, int max)
	{
		string safe = FileLogSink.SafeName(machineName);
		List<RecentAction> list = new List<RecentAction>();
		foreach (LogFileInfo item in from f in ListFiles(logsDir)
			where f.Machine.Equals(safe, StringComparison.OrdinalIgnoreCase)
			select f)
		{
			foreach (string item2 in ReadLinesShared(item.Path).Reverse())
			{
				LogEntry logEntry = LogEntry.TryParse(item2);
				if ((object)logEntry == null || logEntry.Level != LogLevel.End)
				{
					continue;
				}
				ActionStatus? actionStatus = LogEntry.ParseEndStatus(logEntry.Message);
				if (actionStatus.HasValue)
				{
					string message = logEntry.Message;
					int num = logEntry.Message.IndexOf(']') + 1;
					string message2 = message.Substring(num, message.Length - num).Trim();
					list.Add(new RecentAction(logEntry.Time, logEntry.Technician, logEntry.Action, actionStatus.Value, message2));
					if (list.Count >= max)
					{
						return list;
					}
				}
			}
		}
		return list;
	}

	public static IReadOnlyList<string> ReadLinesShared(string path)
	{
		try
		{
			using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			using StreamReader streamReader = new StreamReader(stream, Encoding.UTF8);
			List<string> list = new List<string>();
			string item;
			while ((item = streamReader.ReadLine()) != null)
			{
				list.Add(item);
			}
			return list;
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			return Array.Empty<string>();
		}
	}
}
