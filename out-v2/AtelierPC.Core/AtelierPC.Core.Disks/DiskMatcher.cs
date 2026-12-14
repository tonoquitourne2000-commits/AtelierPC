using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Text.RegularExpressions.Generated;
using AtelierPC.Core.Info;

namespace AtelierPC.Core.Disks;

public static class DiskMatcher
{
	[GeneratedRegex("^/dev/sd([a-z]+)$", RegexOptions.IgnoreCase)]
	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
	private static Regex SdName()
	{
		return _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__SdName_4.Instance;
	}

	public static int? NumberFromDeviceName(string name)
	{
		Match match = SdName().Match(name.Trim());
		if (!match.Success)
		{
			return null;
		}
		int num = 0;
		string text = match.Groups[1].Value.ToLowerInvariant();
		foreach (char c in text)
		{
			num = num * 26 + (c - 97 + 1);
		}
		return num - 1;
	}

	public static string NormalizeSerial(string? s)
	{
		return new string((s ?? string.Empty).Where(char.IsAsciiLetterOrDigit).ToArray()).ToUpperInvariant();
	}

	public static DiskInfo? Match(SmartReport r, IReadOnlyList<DiskInfo> disks)
	{
		string serial = NormalizeSerial(r.Serial);
		if (serial.Length >= 4)
		{
			DiskInfo diskInfo = disks.FirstOrDefault((DiskInfo d) => NormalizeSerial(d.SerialNumber) == serial);
			if (diskInfo != null)
			{
				return diskInfo;
			}
		}
		int? num = NumberFromDeviceName(r.DeviceName);
		if (num.HasValue)
		{
			int n = num.GetValueOrDefault();
			DiskInfo diskInfo2 = disks.FirstOrDefault((DiskInfo d) => d.Number == n);
			if (diskInfo2 != null)
			{
				return diskInfo2;
			}
		}
		string model = NormalizeSerial(r.Model);
		if (model.Length >= 4 && r.CapacityBytes > 0)
		{
			List<DiskInfo> list = disks.Where((DiskInfo d) => NormalizeSerial(d.FriendlyName).Contains(model, StringComparison.Ordinal) && d.SizeBytes > 0 && Math.Abs(d.SizeBytes - r.CapacityBytes) <= r.CapacityBytes / 100).ToList();
			if (list.Count == 1)
			{
				return list[0];
			}
		}
		return null;
	}
}
