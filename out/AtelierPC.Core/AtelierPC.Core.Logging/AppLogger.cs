using System;
using System.Collections.Generic;

namespace AtelierPC.Core.Logging;

public sealed class AppLogger
{
	private readonly List<ILogSink> _sinks = new List<ILogSink>();

	private readonly object _gate = new object();

	public string Technician { get; set; } = "Technicien";

	public event Action<LogEntry>? EntryWritten;

	public void AddSink(ILogSink sink)
	{
		lock (_gate)
		{
			_sinks.Add(sink);
		}
	}

	public void Write(LogLevel level, string action, string message)
	{
		LogEntry logEntry = new LogEntry(DateTime.Now, Technician, level, Redactor.Apply(action), Redactor.Apply(message));
		ILogSink[] array;
		lock (_gate)
		{
			array = _sinks.ToArray();
		}
		ILogSink[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			array2[i].Write(logEntry);
		}
		EntryWritten?.Invoke(logEntry);
	}
}
