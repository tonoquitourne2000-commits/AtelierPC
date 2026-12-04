using System.Reflection;
using System.Text;

namespace AtelierPC.Core.Execution;

/// <summary>
/// Extrait les scripts PowerShell embarqués dans un dossier temporaire propre
/// à la session, et le supprime à la fermeture.
/// </summary>
public sealed class ScriptHost : IScriptHost, IDisposable
{
    private const string Prefix = "AtelierPC.Scripts.";
    private readonly string _dir;
    private readonly HashSet<string> _available = new(StringComparer.OrdinalIgnoreCase);

    public string PowerShellPath { get; }
    public string Directory => _dir;

    public ScriptHost(string? baseTemp = null)
    {
        _dir = Path.Combine(baseTemp ?? Path.GetTempPath(), "AtelierPC_" + Guid.NewGuid().ToString("N")[..12]);
        System.IO.Directory.CreateDirectory(_dir);

        var system = Environment.SystemDirectory;
        PowerShellPath = string.IsNullOrEmpty(system)
            ? "powershell.exe"
            : Path.Combine(system, "WindowsPowerShell", "v1.0", "powershell.exe");

        var asm = typeof(ScriptHost).Assembly;
        foreach (var name in asm.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)))
        {
            var fileName = name[Prefix.Length..];
            using var stream = asm.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var content = reader.ReadToEnd();
            // UTF-8 AVEC BOM : indispensable pour que Windows PowerShell 5.1 lise correctement les accents.
            File.WriteAllText(Path.Combine(_dir, fileName), content, new UTF8Encoding(true));
            _available.Add(fileName);
        }
    }

    public static IReadOnlyList<string> EmbeddedScriptNames() =>
        typeof(ScriptHost).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(Prefix, StringComparison.Ordinal))
            .Select(n => n[Prefix.Length..])
            .ToList();

    public static string ReadEmbeddedScript(string fileName)
    {
        using var stream = typeof(ScriptHost).Assembly.GetManifestResourceStream(Prefix + fileName)
            ?? throw new FileNotFoundException($"Script embarqué introuvable : {fileName}");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    public string GetScriptPath(string scriptName)
    {
        if (!_available.Contains(scriptName))
            throw new FileNotFoundException($"Script embarqué introuvable : {scriptName}");
        return Path.Combine(_dir, scriptName);
    }

    public void Dispose()
    {
        try { System.IO.Directory.Delete(_dir, recursive: true); } catch { /* fichier encore ouvert : %TEMP% fera le ménage */ }
    }
}
