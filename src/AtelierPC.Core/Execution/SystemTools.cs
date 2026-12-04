namespace AtelierPC.Core.Execution;

/// <summary>Emplacement des outils Windows utilisés par les actions.</summary>
public interface ISystemTools
{
    /// <summary>Chemin complet d'un exécutable de System32 (ex. « dism.exe »).</summary>
    string Sys32(string exe);

    /// <summary>Dossier Windows (C:\Windows).</summary>
    string WindowsDir { get; }

    /// <summary>Dossier temporaire de l'utilisateur (%TEMP%).</summary>
    string TempDir { get; }

    /// <summary>Chemin de winget.exe, ou null s'il est introuvable.</summary>
    string? FindWinget();

    /// <summary>Chemin de MpCmdRun.exe (Microsoft Defender), ou null.</summary>
    string? FindDefenderCli();
}

public sealed class SystemTools : ISystemTools
{
    public string WindowsDir => Environment.GetFolderPath(Environment.SpecialFolder.Windows) is { Length: > 0 } w ? w : @"C:\Windows";

    public string TempDir => Path.GetTempPath();

    public string Sys32(string exe)
    {
        var dir = Environment.SystemDirectory;
        return string.IsNullOrEmpty(dir) ? exe : Path.Combine(dir, exe);
    }

    public string? FindWinget()
    {
        // 1. Alias d'exécution de l'utilisateur courant.
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrEmpty(local))
        {
            var alias = Path.Combine(local, "Microsoft", "WindowsApps", "winget.exe");
            if (File.Exists(alias)) return alias;
        }

        // 2. PATH.
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim(), "winget.exe");
                if (File.Exists(candidate)) return candidate;
            }
            catch (ArgumentException) { /* entrée PATH invalide */ }
        }

        // 3. Paquet App Installer installé pour la machine (cas d'un compte administrateur
        //    différent de l'utilisateur connecté, dont le profil n'a pas l'alias).
        try
        {
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var apps = Path.Combine(programFiles, "WindowsApps");
            if (Directory.Exists(apps))
            {
                var best = Directory.GetDirectories(apps, "Microsoft.DesktopAppInstaller_*_x64__8wekyb3d8bbwe")
                    .Select(d => (Dir: d, Version: ParseVersion(Path.GetFileName(d))))
                    .Where(x => File.Exists(Path.Combine(x.Dir, "winget.exe")))
                    .OrderByDescending(x => x.Version)
                    .FirstOrDefault();
                if (best.Dir is not null) return Path.Combine(best.Dir, "winget.exe");
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException) { }

        return null;
    }

    public string? FindDefenderCli()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var path = Path.Combine(programFiles, "Windows Defender", "MpCmdRun.exe");
        return File.Exists(path) ? path : null;
    }

    /// <summary>« Microsoft.DesktopAppInstaller_1.24.25200.0_x64__8wekyb3d8bbwe » → 1.24.25200.0.</summary>
    public static Version ParseVersion(string folderName)
    {
        var parts = folderName.Split('_');
        return parts.Length > 1 && Version.TryParse(parts[1], out var v) ? v : new Version(0, 0);
    }
}
