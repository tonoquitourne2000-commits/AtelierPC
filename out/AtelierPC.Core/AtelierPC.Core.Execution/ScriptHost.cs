using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace AtelierPC.Core.Execution;

public sealed class ScriptHost : IScriptHost, IDisposable
{
	private const string Prefix = "AtelierPC.Scripts.";

	private readonly string _dir;

	private readonly HashSet<string> _available = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	public string PowerShellPath { get; }

	public string Directory => _dir;

	public ScriptHost(string? baseTemp = null)
	{
		_dir = Path.Combine(baseTemp ?? Path.GetTempPath(), "AtelierPC_" + Guid.NewGuid().ToString("N").Substring(0, 12));
		System.IO.Directory.CreateDirectory(_dir);
		string systemDirectory = Environment.SystemDirectory;
		PowerShellPath = (string.IsNullOrEmpty(systemDirectory) ? "powershell.exe" : Path.Combine(systemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"));
		Assembly assembly = typeof(ScriptHost).Assembly;
		foreach (string item in from n in assembly.GetManifestResourceNames()
			where n.StartsWith("AtelierPC.Scripts.", StringComparison.Ordinal)
			select n)
		{
			string text = item;
			int length = "AtelierPC.Scripts.".Length;
			string text2 = text.Substring(length, text.Length - length);
			using Stream stream = assembly.GetManifestResourceStream(item);
			using StreamReader streamReader = new StreamReader(stream, Encoding.UTF8);
			string contents = streamReader.ReadToEnd();
			File.WriteAllText(Path.Combine(_dir, text2), contents, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
			_available.Add(text2);
		}
	}

	public static IReadOnlyList<string> EmbeddedScriptNames()
	{
		return (from n in typeof(ScriptHost).Assembly.GetManifestResourceNames()
			where n.StartsWith("AtelierPC.Scripts.", StringComparison.Ordinal)
			select n).Select((string n) =>
		{
			int length = "AtelierPC.Scripts.".Length;
			return n.Substring(length, n.Length - length);
		}).ToList();
	}

	public static string ReadEmbeddedScript(string fileName)
	{
		using Stream stream = typeof(ScriptHost).Assembly.GetManifestResourceStream("AtelierPC.Scripts." + fileName) ?? throw new FileNotFoundException("Script embarqué introuvable : " + fileName);
		using StreamReader streamReader = new StreamReader(stream, Encoding.UTF8);
		return streamReader.ReadToEnd();
	}

	public string GetScriptPath(string scriptName)
	{
		if (!_available.Contains(scriptName))
		{
			throw new FileNotFoundException("Script embarqué introuvable : " + scriptName);
		}
		return Path.Combine(_dir, scriptName);
	}

	public void Dispose()
	{
		try
		{
			System.IO.Directory.Delete(_dir, recursive: true);
		}
		catch
		{
		}
	}
}
