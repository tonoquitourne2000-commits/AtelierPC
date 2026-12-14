using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;

namespace AtelierPC.Core.Disks;

public static class SmartService
{
	public const string RelativePath = "Outils\\smartmontools\\smartctl.exe";

	public static string? FindSmartctl(KitPaths paths)
	{
		string text = paths.Resolve("Outils\\smartmontools\\smartctl.exe");
		if (!File.Exists(text))
		{
			return null;
		}
		return text;
	}

	public static async Task<IReadOnlyList<SmartParser.ScannedDevice>> ScanAsync(ActionContext ctx, string smartctl)
	{
		return SmartParser.ParseScan((await ctx.Exec(new ProcessSpec(smartctl, new string[2] { "--scan-open", "-j" })
		{
			ReadOnly = true,
			QuietOutput = true,
			Encoding = OutputEncoding.Utf8,
			Timeout = TimeSpan.FromMinutes(2L)
		}).ConfigureAwait(continueOnCapturedContext: false)).Text);
	}

	public static async Task<SmartReport?> ReadAsync(ActionContext ctx, string smartctl, SmartParser.ScannedDevice device)
	{
		List<string> arguments = new List<string> { "-j", "-a", "-d", device.Type, device.Name };
		ProcessOutcome processOutcome = await ctx.Exec(new ProcessSpec(smartctl, arguments)
		{
			ReadOnly = true,
			QuietOutput = true,
			Encoding = OutputEncoding.Utf8,
			Timeout = TimeSpan.FromMinutes(2L)
		}).ConfigureAwait(continueOnCapturedContext: false);
		if (SmartParser.IsFatal(processOutcome.ExitCode))
		{
			return null;
		}
		return SmartParser.ParseReport(processOutcome.Text, processOutcome.ExitCode);
	}

	public static async Task<IReadOnlyList<SmartReport>> ReadAllAsync(ActionContext ctx, string smartctl)
	{
		List<SmartReport> list = new List<SmartReport>();
		foreach (SmartParser.ScannedDevice item in await ScanAsync(ctx, smartctl).ConfigureAwait(continueOnCapturedContext: false))
		{
			ctx.Token.ThrowIfCancellationRequested();
			SmartReport smartReport = await ReadAsync(ctx, smartctl, item).ConfigureAwait(continueOnCapturedContext: false);
			if (smartReport != null)
			{
				list.Add(smartReport);
			}
		}
		return list;
	}
}
