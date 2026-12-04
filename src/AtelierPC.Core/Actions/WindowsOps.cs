using System.Text;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;
using AtelierPC.Core.Parsing;
using AtelierPC.Core.State;

namespace AtelierPC.Core.Actions;

/// <summary>Opérations Windows élémentaires réutilisées par les actions.</summary>
public static class WindowsOps
{
    public const string MountMgrKey = @"HKLM\SYSTEM\CurrentControlSet\Services\mountmgr";
    public const string PartMgrKey = @"HKLM\SYSTEM\CurrentControlSet\Services\partmgr\Parameters";

    // --- Registre (reg.exe) -------------------------------------------------

    public static async Task<uint?> RegQueryDword(ActionContext ctx, string key, string name)
    {
        var o = await ctx.Read(ctx.Tools.Sys32("reg.exe"), "query", key, "/v", name).ConfigureAwait(false);
        return o.ExitCode == 0 ? WindowsOutputParsers.ParseRegDword(o.Text, name) : null;
    }

    public static async Task<string?> RegQueryString(ActionContext ctx, string key, string name)
    {
        var o = await ctx.Read(ctx.Tools.Sys32("reg.exe"), "query", key, "/v", name).ConfigureAwait(false);
        return o.ExitCode == 0 ? WindowsOutputParsers.ParseRegString(o.Text, name) : null;
    }

    public static async Task<bool> RegKeyExists(ActionContext ctx, string key)
    {
        var o = await ctx.Read(ctx.Tools.Sys32("reg.exe"), "query", key).ConfigureAwait(false);
        return o.ExitCode == 0;
    }

    public static async Task<bool> RegAddDword(ActionContext ctx, string key, string name, uint value)
    {
        var o = await ctx.Exec(ctx.Tools.Sys32("reg.exe"), "add", key, "/v", name, "/t", "REG_DWORD", "/d", value.ToString(), "/f").ConfigureAwait(false);
        return o.ExitCode == 0;
    }

    public static async Task<bool> RegAddString(ActionContext ctx, string key, string name, string value)
    {
        var o = await ctx.Exec(ctx.Tools.Sys32("reg.exe"), "add", key, "/v", name, "/t", "REG_SZ", "/d", value, "/f").ConfigureAwait(false);
        return o.ExitCode == 0;
    }

    /// <summary>Crée la clé avec une valeur par défaut vide (« reg add … /ve /f »).</summary>
    public static async Task<bool> RegAddEmptyDefault(ActionContext ctx, string key)
    {
        var o = await ctx.Exec(ctx.Tools.Sys32("reg.exe"), "add", key, "/ve", "/f").ConfigureAwait(false);
        return o.ExitCode == 0;
    }

    /// <summary>Supprime une valeur. Une valeur déjà absente n'est pas une erreur.</summary>
    public static async Task<bool> RegDeleteValue(ActionContext ctx, string key, string name)
    {
        if (!ctx.Simulation && await RegQueryRaw(ctx, key, name).ConfigureAwait(false) is false) return true;
        var o = await ctx.Exec(ctx.Tools.Sys32("reg.exe"), "delete", key, "/v", name, "/f").ConfigureAwait(false);
        return o.ExitCode == 0;
    }

    /// <summary>Supprime une clé et ses sous-clés. Une clé déjà absente n'est pas une erreur.</summary>
    public static async Task<bool> RegDeleteKey(ActionContext ctx, string key)
    {
        if (!ctx.Simulation && !await RegKeyExists(ctx, key).ConfigureAwait(false)) return true;
        var o = await ctx.Exec(ctx.Tools.Sys32("reg.exe"), "delete", key, "/f").ConfigureAwait(false);
        return o.ExitCode == 0;
    }

    private static async Task<bool> RegQueryRaw(ActionContext ctx, string key, string name)
    {
        var o = await ctx.Read(ctx.Tools.Sys32("reg.exe"), "query", key, "/v", name).ConfigureAwait(false);
        return o.ExitCode == 0;
    }

    // --- diskpart ------------------------------------------------------------

    /// <summary>Exécute une suite de commandes diskpart via un fichier script temporaire.</summary>
    public static async Task<ProcessOutcome> Diskpart(ActionContext ctx, params string[] commands)
    {
        if (ctx.Simulation)
        {
            ctx.MarkSimulated();
            foreach (var c in commands) ctx.Info($"[SIMULATION] diskpart : {c}");
            return new ProcessOutcome(0, Array.Empty<string>(), Simulated: true);
        }
        var file = Path.Combine(Path.GetTempPath(), $"atelierpc_diskpart_{Guid.NewGuid():N}.txt");
        try
        {
            await File.WriteAllTextAsync(file, string.Join("\r\n", commands.Append("exit")) + "\r\n", Encoding.ASCII, ctx.Token).ConfigureAwait(false);
            ctx.Info("diskpart : " + string.Join(" ; ", commands));
            return await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("diskpart.exe"), new[] { "/s", file })).ConfigureAwait(false);
        }
        finally
        {
            try { File.Delete(file); } catch { /* fichier temporaire */ }
        }
    }

    // --- TRIM ------------------------------------------------------------------

    public static async Task<(bool? Ntfs, bool? Refs)> ReadTrimDisabled(ActionContext ctx)
    {
        var o = await ctx.Read(ctx.Tools.Sys32("fsutil.exe"), "behavior", "query", "DisableDeleteNotify").ConfigureAwait(false);
        return WindowsOutputParsers.ParseTrim(o.Text);
    }

    public static async Task<bool> SetTrimDisabled(ActionContext ctx, string fileSystem, bool disabled)
    {
        var o = await ctx.Exec(ctx.Tools.Sys32("fsutil.exe"), "behavior", "set", "DisableDeleteNotify", fileSystem, disabled ? "1" : "0").ConfigureAwait(false);
        return o.ExitCode == 0;
    }

    // --- Alimentation -----------------------------------------------------------

    public static async Task<Guid?> ReadActiveScheme(ActionContext ctx)
    {
        var o = await ctx.Read(ctx.Tools.Sys32("powercfg.exe"), "/getactivescheme").ConfigureAwait(false);
        return WindowsOutputParsers.ParseActiveScheme(o.Text);
    }

    public static async Task<(uint Ac, uint Dc)?> ReadPowerSetting(ActionContext ctx, string scheme, string subGroup, string setting)
    {
        var o = await ctx.Read(ctx.Tools.Sys32("powercfg.exe"), "/query", scheme, subGroup, setting).ConfigureAwait(false);
        return o.ExitCode == 0 ? WindowsOutputParsers.ParseAcDcIndices(o.Text) : null;
    }

    public static async Task<bool> SetPowerAc(ActionContext ctx, string scheme, string subGroup, string setting, uint value)
    {
        var o = await ctx.Exec(ctx.Tools.Sys32("powercfg.exe"), "/setacvalueindex", scheme, subGroup, setting, value.ToString()).ConfigureAwait(false);
        return o.ExitCode == 0;
    }

    public static async Task<bool> ActivateScheme(ActionContext ctx, string scheme)
    {
        var o = await ctx.Exec(ctx.Tools.Sys32("powercfg.exe"), "/setactive", scheme).ConfigureAwait(false);
        return o.ExitCode == 0;
    }

    // --- Services ------------------------------------------------------------------

    public static async Task<bool?> IsServiceRunning(ActionContext ctx, string service)
    {
        var o = await ctx.Read(ctx.Tools.Sys32("sc.exe"), "query", service).ConfigureAwait(false);
        return WindowsOutputParsers.ParseServiceRunning(o.Text);
    }

    public static async Task<bool> StopService(ActionContext ctx, string service)
    {
        var o = await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("net.exe"), new[] { "stop", service, "/y" }) { Timeout = TimeSpan.FromMinutes(2) }).ConfigureAwait(false);
        // 2 = déjà arrêté (« Le service … n'est pas lancé »).
        return o.ExitCode is 0 or 2 || await IsServiceRunning(ctx, service).ConfigureAwait(false) is false;
    }

    public static async Task<bool> StartService(ActionContext ctx, string service)
    {
        var o = await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("net.exe"), new[] { "start", service }) { Timeout = TimeSpan.FromMinutes(2) }).ConfigureAwait(false);
        return o.ExitCode is 0 or 2 || await IsServiceRunning(ctx, service).ConfigureAwait(false) is true;
    }

    // --- État « mode labo » -----------------------------------------------------------

    /// <summary>Lit l'état actuel des réglages concernés par le mode labo.</summary>
    public static async Task<LabSnapshot> ReadLabState(ActionContext ctx, string technician)
    {
        var snap = new LabSnapshot
        {
            MachineName = ctx.MachineName,
            CreatedAt = ctx.Now(),
            Technician = technician,
            NoAutoMount = await RegQueryDword(ctx, MountMgrKey, "NoAutoMount").ConfigureAwait(false),
            SanPolicy = await RegQueryDword(ctx, PartMgrKey, "SanPolicy").ConfigureAwait(false),
        };
        (snap.TrimNtfsDisabled, snap.TrimRefsDisabled) = await ReadTrimDisabled(ctx).ConfigureAwait(false);
        snap.PowerScheme = await ReadActiveScheme(ctx).ConfigureAwait(false);
        if (snap.PowerScheme is { } g)
        {
            snap.StandbyAcSeconds = (await ReadPowerSetting(ctx, g.ToString(), "SUB_SLEEP", "STANDBYIDLE").ConfigureAwait(false))?.Ac;
            snap.DiskAcSeconds = (await ReadPowerSetting(ctx, g.ToString(), "SUB_DISK", "DISKIDLE").ConfigureAwait(false))?.Ac;
        }
        return snap;
    }

    public static bool AutomountEnabled(LabSnapshot s) => s.NoAutoMount is null or 0;

    public static string DescribeSeconds(uint? seconds) => seconds switch
    {
        null => "Inconnu",
        0 => "Jamais",
        < 60 => $"{seconds} s",
        _ when seconds % 3600 == 0 => $"{seconds / 3600} h",
        _ => $"{seconds / 60} min",
    };

    /// <summary>Résultat d'une liste de vérifications : chaque échec est cité.</summary>
    public static ActionResult Summarize(IEnumerable<(bool Ok, string What)> checks, string okMessage)
    {
        var failed = checks.Where(c => !c.Ok).Select(c => c.What).ToList();
        return failed.Count == 0
            ? ActionResult.Ok(okMessage)
            : ActionResult.Warning($"Partiellement appliqué. Non appliqué : {string.Join(", ", failed)}.");
    }
}
