using System;
using System.Globalization;
using AtelierPC.Core.Model;

namespace AtelierPC.Core.Logging;

public sealed record LogEntry(DateTime Time, string Technician, LogLevel Level, string Action, string Message)
{
	public static string LevelLabel(LogLevel l)
	{
		return l switch
		{
			LogLevel.Ok => "OK", 
			LogLevel.Warn => "AVERT", 
			LogLevel.Error => "ERREUR", 
			LogLevel.Command => "CMD", 
			LogLevel.Output => "SORTIE", 
			LogLevel.Start => "DEBUT", 
			LogLevel.End => "FIN", 
			_ => "INFO", 
		};
	}

	public static LogLevel? ParseLevel(string s)
	{
		return s.Trim() switch
		{
			"OK" => (LogLevel?)LogLevel.Ok, 
			"AVERT" => LogLevel.Warn, 
			"ERREUR" => LogLevel.Error, 
			"CMD" => LogLevel.Command, 
			"SORTIE" => LogLevel.Output, 
			"DEBUT" => LogLevel.Start, 
			"FIN" => LogLevel.End, 
			"INFO" => LogLevel.Info, 
			_ => null, 
		};
	}

	public string ToFileLine()
	{
		return $"{Time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} | {Sanitize(Technician)} | {LevelLabel(Level),-6} | {Sanitize(Action)} | {Message.Replace("\r", " ").Replace("\n", " ")}";
	}

	private static string Sanitize(string s)
	{
		return s.Replace("|", "/").Replace("\r", " ").Replace("\n", " ")
			.Trim();
	}

	public static LogEntry? TryParse(string line)
	{
		string[] array = line.Split(" | ", 5);
		if (array.Length < 5)
		{
			return null;
		}
		if (!DateTime.TryParseExact(array[0], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
		{
			return null;
		}
		LogLevel? logLevel = ParseLevel(array[2]);
		if (!logLevel.HasValue)
		{
			return null;
		}
		return new LogEntry(result, array[1].Trim(), logLevel.Value, array[3].Trim(), array[4]);
	}

	public static string EndMessage(ActionResult r)
	{
		return $"[{StatusLabel(r.Status)}] {r.Message}{(r.RebootRequired ? " (redémarrage nécessaire)" : string.Empty)}";
	}

	public static string StatusLabel(ActionStatus s)
	{
		return s switch
		{
			ActionStatus.Reussi => "Réussi", 
			ActionStatus.ReussiAvecAvertissements => "Avertissements", 
			ActionStatus.Echec => "Échec", 
			_ => "Annulé", 
		};
	}

	public static ActionStatus? ParseEndStatus(string message)
	{
		if (message.StartsWith("[Réussi]", StringComparison.Ordinal))
		{
			return ActionStatus.Reussi;
		}
		if (message.StartsWith("[Avertissements]", StringComparison.Ordinal))
		{
			return ActionStatus.ReussiAvecAvertissements;
		}
		if (message.StartsWith("[Échec]", StringComparison.Ordinal))
		{
			return ActionStatus.Echec;
		}
		if (message.StartsWith("[Annulé]", StringComparison.Ordinal))
		{
			return ActionStatus.Annule;
		}
		return null;
	}
}
