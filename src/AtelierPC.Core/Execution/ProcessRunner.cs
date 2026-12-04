using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace AtelierPC.Core.Execution;

/// <summary>Encodage de la sortie d'un outil en ligne de commande.</summary>
public enum OutputEncoding
{
    /// <summary>Page de code OEM de la console (850 en français) : dism, diskpart, fsutil, net, sc…</summary>
    Oem,
    /// <summary>UTF-8 : scripts PowerShell d'AtelierPC, winget.</summary>
    Utf8,
    /// <summary>UTF-16 LE : sfc.exe écrit en UTF-16 quand sa sortie est redirigée.</summary>
    Utf16,
}

/// <summary>Description d'une commande externe à lancer.</summary>
public sealed record ProcessSpec(string FileName, IReadOnlyList<string> Arguments)
{
    public OutputEncoding Encoding { get; init; } = OutputEncoding.Oem;

    /// <summary>Texte envoyé sur l'entrée standard (ex. clé de licence). Jamais journalisé.</summary>
    public string? SecretStdin { get; init; }

    /// <summary>Commande sans effet sur le système : exécutée même en mode simulation.</summary>
    public bool ReadOnly { get; init; }

    /// <summary>Durée maximale avant arrêt forcé. Null = pas de limite.</summary>
    public TimeSpan? Timeout { get; init; }

    /// <summary>Ne pas recopier chaque ligne de sortie dans le journal (sorties volumineuses).</summary>
    public bool QuietOutput { get; init; }

    /// <summary>Lancer sans attendre la fin ni lire la sortie (fenêtre ouverte pour l'utilisateur).</summary>
    public bool Detached { get; init; }

    public string DisplayCommand =>
        Arguments.Count == 0 ? Path.GetFileName(FileName) : $"{Path.GetFileName(FileName)} {string.Join(' ', Arguments.Select(Quote))}";

    private static string Quote(string a) => a.Length == 0 || a.Contains(' ') ? $"\"{a}\"" : a;
}

public sealed record ProcessOutcome(int ExitCode, IReadOnlyList<string> Lines, bool TimedOut = false, bool Simulated = false)
{
    public string Text => string.Join(Environment.NewLine, Lines);
}

public interface IProcessRunner
{
    /// <summary>
    /// Lance la commande et attend sa fin. <paramref name="onLine"/> reçoit chaque ligne
    /// (déjà nettoyée) au fil de l'eau. Lève <see cref="OperationCanceledException"/> si annulé.
    /// </summary>
    Task<ProcessOutcome> RunAsync(ProcessSpec spec, Action<string>? onLine, CancellationToken cancellationToken);
}

/// <summary>Lancement réel des processus.</summary>
public sealed class ProcessRunner : IProcessRunner
{
    static ProcessRunner()
    {
        // Rend disponibles les pages de code OEM (850…) sous .NET.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static Encoding ResolveEncoding(OutputEncoding encoding) => encoding switch
    {
        OutputEncoding.Utf8 => new UTF8Encoding(false),
        OutputEncoding.Utf16 => Encoding.Unicode,
        _ => GetOemEncoding(),
    };

    private static Encoding GetOemEncoding()
    {
        try
        {
            int cp = CultureInfo.CurrentCulture.TextInfo.OEMCodePage;
            return Encoding.GetEncoding(cp > 0 ? cp : 850);
        }
        catch
        {
            return Encoding.GetEncoding(850);
        }
    }

    public async Task<ProcessOutcome> RunAsync(ProcessSpec spec, Action<string>? onLine, CancellationToken cancellationToken)
    {
        if (spec.Detached) return StartDetached(spec);

        var psi = new ProcessStartInfo(spec.FileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = spec.SecretStdin is not null,
            StandardOutputEncoding = ResolveEncoding(spec.Encoding),
            StandardErrorEncoding = ResolveEncoding(spec.Encoding),
        };
        foreach (var a in spec.Arguments) psi.ArgumentList.Add(a);

        var lines = new List<string>();
        var cleaner = new OutputCleaner();
        object gate = new();

        void Handle(string raw)
        {
            lock (gate)
            {
                foreach (var line in cleaner.Clean(raw))
                {
                    lines.Add(line);
                    onLine?.Invoke(line);
                }
            }
        }

        using var process = new Process { StartInfo = psi };
        try
        {
            if (!process.Start())
                throw new InvalidOperationException($"Impossible de lancer {spec.FileName}.");
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new InvalidOperationException($"Impossible de lancer {Path.GetFileName(spec.FileName)} : {ex.Message}", ex);
        }

        // Lecture par blocs, découpée sur \r ET \n : les barres de progression
        // de dism et sfc se mettent à jour avec \r, sans jamais finir la ligne.
        var stdout = PumpAsync(process.StandardOutput, Handle);
        var stderr = PumpAsync(process.StandardError, Handle);

        if (spec.SecretStdin is not null)
        {
            try
            {
                await process.StandardInput.WriteLineAsync(spec.SecretStdin.AsMemory(), cancellationToken).ConfigureAwait(false);
                process.StandardInput.Close();
            }
            catch (IOException) { /* le processus s'est déjà arrêté : son code de sortie le dira */ }
        }

        using var timeoutCts = spec.Timeout is { } t ? new CancellationTokenSource(t) : new CancellationTokenSource();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
        try
        {
            await process.WaitForExitAsync(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            await DrainAsync(stdout, stderr).ConfigureAwait(false);
            if (cancellationToken.IsCancellationRequested) throw;
            lock (gate) return new ProcessOutcome(-1, lines.ToList(), TimedOut: true);
        }

        await DrainAsync(stdout, stderr).ConfigureAwait(false);
        lock (gate) return new ProcessOutcome(process.ExitCode, lines.ToList());
    }

    private static ProcessOutcome StartDetached(ProcessSpec spec)
    {
        var psi = new ProcessStartInfo(spec.FileName) { UseShellExecute = false };
        foreach (var a in spec.Arguments) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new InvalidOperationException($"Impossible de lancer {spec.FileName}.");
        return new ProcessOutcome(0, Array.Empty<string>());
    }

    private static async Task DrainAsync(Task a, Task b)
    {
        // Les flux se ferment à la fin du processus ; on borne l'attente au cas où
        // un processus enfant garderait la sortie ouverte.
        await Task.WhenAny(Task.WhenAll(a, b), Task.Delay(TimeSpan.FromSeconds(5))).ConfigureAwait(false);
    }

    /// <summary>Lit un flux et appelle <paramref name="onSegment"/> pour chaque segment terminé par \r ou \n.</summary>
    internal static async Task PumpAsync(TextReader reader, Action<string> onSegment)
    {
        var buffer = new char[4096];
        var current = new StringBuilder();
        try
        {
            int read;
            while ((read = await reader.ReadAsync(buffer.AsMemory()).ConfigureAwait(false)) > 0)
            {
                for (int i = 0; i < read; i++)
                {
                    char c = buffer[i];
                    if (c is '\r' or '\n')
                    {
                        if (current.Length > 0) { onSegment(current.ToString()); current.Clear(); }
                    }
                    else
                    {
                        current.Append(c);
                    }
                }
            }
        }
        catch (ObjectDisposedException) { }
        catch (IOException) { }
        if (current.Length > 0) onSegment(current.ToString());
    }

    private static void TryKill(Process p)
    {
        try { if (!p.HasExited) p.Kill(entireProcessTree: true); } catch { /* déjà terminé */ }
    }
}
