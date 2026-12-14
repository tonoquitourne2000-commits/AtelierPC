using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;
using AtelierPC.Core.Parsing;
using AtelierPC.Core.State;

namespace AtelierPC.Core.Actions;

public static class WindowsOps
{
	public const string MountMgrKey = "HKLM\\SYSTEM\\CurrentControlSet\\Services\\mountmgr";

	public const string PartMgrKey = "HKLM\\SYSTEM\\CurrentControlSet\\Services\\partmgr\\Parameters";

	public static async Task<uint?> RegQueryDword(ActionContext ctx, string key, string name)
	{
		ProcessOutcome processOutcome = await ctx.Read(ctx.Tools.Sys32("reg.exe"), "query", key, "/v", name).ConfigureAwait(continueOnCapturedContext: false);
		return (processOutcome.ExitCode == 0) ? WindowsOutputParsers.ParseRegDword(processOutcome.Text, name) : ((uint?)null);
	}

	public static async Task<string?> RegQueryString(ActionContext ctx, string key, string name)
	{
		ProcessOutcome processOutcome = await ctx.Read(ctx.Tools.Sys32("reg.exe"), "query", key, "/v", name).ConfigureAwait(continueOnCapturedContext: false);
		return (processOutcome.ExitCode == 0) ? WindowsOutputParsers.ParseRegString(processOutcome.Text, name) : null;
	}

	public static async Task<bool> RegKeyExists(ActionContext ctx, string key)
	{
		return (await ctx.Read(ctx.Tools.Sys32("reg.exe"), "query", key).ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0;
	}

	public static async Task<bool> RegAddDword(ActionContext ctx, string key, string name, uint value)
	{
		return (await ctx.Exec(ctx.Tools.Sys32("reg.exe"), "add", key, "/v", name, "/t", "REG_DWORD", "/d", value.ToString(), "/f").ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0;
	}

	public static async Task<bool> RegAddString(ActionContext ctx, string key, string name, string value)
	{
		return (await ctx.Exec(ctx.Tools.Sys32("reg.exe"), "add", key, "/v", name, "/t", "REG_SZ", "/d", value, "/f").ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0;
	}

	public static async Task<bool> RegAddEmptyDefault(ActionContext ctx, string key)
	{
		return (await ctx.Exec(ctx.Tools.Sys32("reg.exe"), "add", key, "/ve", "/f").ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0;
	}

	public static async Task<bool> RegDeleteValue(ActionContext ctx, string key, string name)
	{
		bool flag = !ctx.Simulation;
		if (flag)
		{
			flag = !(await RegQueryRaw(ctx, key, name).ConfigureAwait(continueOnCapturedContext: false));
		}
		if (flag)
		{
			return true;
		}
		return (await ctx.Exec(ctx.Tools.Sys32("reg.exe"), "delete", key, "/v", name, "/f").ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0;
	}

	public static async Task<bool> RegDeleteKey(ActionContext ctx, string key)
	{
		bool flag = !ctx.Simulation;
		if (flag)
		{
			flag = !(await RegKeyExists(ctx, key).ConfigureAwait(continueOnCapturedContext: false));
		}
		if (flag)
		{
			return true;
		}
		return (await ctx.Exec(ctx.Tools.Sys32("reg.exe"), "delete", key, "/f").ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0;
	}

	private static async Task<bool> RegQueryRaw(ActionContext ctx, string key, string name)
	{
		return (await ctx.Read(ctx.Tools.Sys32("reg.exe"), "query", key, "/v", name).ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0;
	}

	public static async Task<ProcessOutcome> Diskpart(ActionContext ctx, params string[] commands)
	{
		if (ctx.Simulation)
		{
			ctx.MarkSimulated();
			foreach (string text in commands)
			{
				ctx.Info("[SIMULATION] diskpart : " + text);
			}
			return new ProcessOutcome(0, Array.Empty<string>(), TimedOut: false, Simulated: true);
		}
		string file = Path.Combine(Path.GetTempPath(), $"atelierpc_diskpart_{Guid.NewGuid():N}.txt");
		try
		{
			await File.WriteAllTextAsync(file, string.Join("\r\n", commands.Append("exit")) + "\r\n", Encoding.ASCII, ctx.Token).ConfigureAwait(continueOnCapturedContext: false);
			ctx.Info("diskpart : " + string.Join(" ; ", commands));
			return await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("diskpart.exe"), new string[2] { "/s", file })).ConfigureAwait(continueOnCapturedContext: false);
		}
		finally
		{
			try
			{
				File.Delete(file);
			}
			catch
			{
			}
		}
	}

	public static async Task<(bool? Ntfs, bool? Refs)> ReadTrimDisabled(ActionContext ctx)
	{
		return WindowsOutputParsers.ParseTrim((await ctx.Read(ctx.Tools.Sys32("fsutil.exe"), "behavior", "query", "DisableDeleteNotify").ConfigureAwait(continueOnCapturedContext: false)).Text);
	}

	public static async Task<bool> SetTrimDisabled(ActionContext ctx, string fileSystem, bool disabled)
	{
		return (await ctx.Exec(ctx.Tools.Sys32("fsutil.exe"), "behavior", "set", "DisableDeleteNotify", fileSystem, disabled ? "1" : "0").ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0;
	}

	public static async Task<Guid?> ReadActiveScheme(ActionContext ctx)
	{
		return WindowsOutputParsers.ParseActiveScheme((await ctx.Read(ctx.Tools.Sys32("powercfg.exe"), "/getactivescheme").ConfigureAwait(continueOnCapturedContext: false)).Text);
	}

	public static async Task<(uint Ac, uint Dc)?> ReadPowerSetting(ActionContext ctx, string scheme, string subGroup, string setting)
	{
		ProcessOutcome processOutcome = await ctx.Read(ctx.Tools.Sys32("powercfg.exe"), "/query", scheme, subGroup, setting).ConfigureAwait(continueOnCapturedContext: false);
		return (processOutcome.ExitCode == 0) ? WindowsOutputParsers.ParseAcDcIndices(processOutcome.Text) : (((uint, uint)?)null);
	}

	public static async Task<bool> SetPowerAc(ActionContext ctx, string scheme, string subGroup, string setting, uint value)
	{
		return (await ctx.Exec(ctx.Tools.Sys32("powercfg.exe"), "/setacvalueindex", scheme, subGroup, setting, value.ToString()).ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0;
	}

	public static async Task<bool> ActivateScheme(ActionContext ctx, string scheme)
	{
		return (await ctx.Exec(ctx.Tools.Sys32("powercfg.exe"), "/setactive", scheme).ConfigureAwait(continueOnCapturedContext: false)).ExitCode == 0;
	}

	public static async Task<bool?> IsServiceRunning(ActionContext ctx, string service)
	{
		return WindowsOutputParsers.ParseServiceRunning((await ctx.Read(ctx.Tools.Sys32("sc.exe"), "query", service).ConfigureAwait(continueOnCapturedContext: false)).Text);
	}

	public static async Task<bool> StopService(ActionContext ctx, string service)
	{
		int exitCode = (await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("net.exe"), new string[3] { "stop", service, "/y" })
		{
			Timeout = TimeSpan.FromMinutes(2L)
		}).ConfigureAwait(continueOnCapturedContext: false)).ExitCode;
		bool flag = ((exitCode == 0 || exitCode == 2) ? true : false);
		bool flag2 = flag;
		if (!flag2)
		{
			flag2 = (!(await IsServiceRunning(ctx, service).ConfigureAwait(continueOnCapturedContext: false))) ?? false;
		}
		return flag2;
	}

	public static async Task<bool> StartService(ActionContext ctx, string service)
	{
		int exitCode = (await ctx.Exec(new ProcessSpec(ctx.Tools.Sys32("net.exe"), new string[2] { "start", service })
		{
			Timeout = TimeSpan.FromMinutes(2L)
		}).ConfigureAwait(continueOnCapturedContext: false)).ExitCode;
		bool flag = ((exitCode == 0 || exitCode == 2) ? true : false);
		bool flag2 = flag;
		if (!flag2)
		{
			flag2 = (await IsServiceRunning(ctx, service).ConfigureAwait(continueOnCapturedContext: false)) ?? false;
		}
		return flag2;
	}

	public static async Task<LabSnapshot> ReadLabState(ActionContext ctx, string technician)
	{
		LabSnapshot snap = new LabSnapshot
		{
			MachineName = ctx.MachineName,
			CreatedAt = ctx.Now(),
			Technician = technician,
			NoAutoMount = await RegQueryDword(ctx, "HKLM\\SYSTEM\\CurrentControlSet\\Services\\mountmgr", "NoAutoMount").ConfigureAwait(continueOnCapturedContext: false),
			SanPolicy = await RegQueryDword(ctx, "HKLM\\SYSTEM\\CurrentControlSet\\Services\\partmgr\\Parameters", "SanPolicy").ConfigureAwait(continueOnCapturedContext: false)
		};
		LabSnapshot labSnapshot = snap;
		LabSnapshot labSnapshot2 = snap;
		(bool?, bool?) tuple = await ReadTrimDisabled(ctx).ConfigureAwait(continueOnCapturedContext: false);
		labSnapshot.TrimNtfsDisabled = tuple.Item1;
		labSnapshot2.TrimRefsDisabled = tuple.Item2;
		labSnapshot2 = snap;
		labSnapshot2.PowerScheme = await ReadActiveScheme(ctx).ConfigureAwait(continueOnCapturedContext: false);
		Guid? powerScheme = snap.PowerScheme;
		if (powerScheme.HasValue)
		{
			Guid g = powerScheme.GetValueOrDefault();
			labSnapshot2 = snap;
			labSnapshot2.StandbyAcSeconds = (await ReadPowerSetting(ctx, g.ToString(), "SUB_SLEEP", "STANDBYIDLE").ConfigureAwait(continueOnCapturedContext: false))?.Item1;
			labSnapshot2 = snap;
			labSnapshot2.DiskAcSeconds = (await ReadPowerSetting(ctx, g.ToString(), "SUB_DISK", "DISKIDLE").ConfigureAwait(continueOnCapturedContext: false))?.Item1;
		}
		return snap;
	}

	public static bool AutomountEnabled(LabSnapshot s)
	{
		uint? noAutoMount = s.NoAutoMount;
		if (!noAutoMount.HasValue || noAutoMount.GetValueOrDefault() == 0)
		{
			return true;
		}
		return false;
	}

	public static string DescribeSeconds(uint? seconds)
	{
		switch (seconds)
		{
		case null:
			return "Inconnu";
		case 0u:
			return "Jamais";
		case 1u:
		case 2u:
		case 3u:
		case 4u:
		case 5u:
		case 6u:
		case 7u:
		case 8u:
		case 9u:
		case 10u:
		case 11u:
		case 12u:
		case 13u:
		case 14u:
		case 15u:
		case 16u:
		case 17u:
		case 18u:
		case 19u:
		case 20u:
		case 21u:
		case 22u:
		case 23u:
		case 24u:
		case 25u:
		case 26u:
		case 27u:
		case 28u:
		case 29u:
		case 30u:
		case 31u:
		case 32u:
		case 33u:
		case 34u:
		case 35u:
		case 36u:
		case 37u:
		case 38u:
		case 39u:
		case 40u:
		case 41u:
		case 42u:
		case 43u:
		case 44u:
		case 45u:
		case 46u:
		case 47u:
		case 48u:
		case 49u:
		case 50u:
		case 51u:
		case 52u:
		case 53u:
		case 54u:
		case 55u:
		case 56u:
		case 57u:
		case 58u:
		case 59u:
			return $"{seconds} s";
		default:
			if (seconds % 3600 != 0)
			{
				return $"{seconds / 60} min";
			}
			return $"{seconds / 3600} h";
		}
	}

	public static ActionResult Summarize(IEnumerable<(bool Ok, string What)> checks, string okMessage)
	{
		List<string> list = (from c in checks
			where !c.Ok
			select c.What).ToList();
		if (list.Count != 0)
		{
			return ActionResult.Warning("Partiellement appliqué. Non appliqué : " + string.Join(", ", list) + ".");
		}
		return ActionResult.Ok(okMessage);
	}
}
