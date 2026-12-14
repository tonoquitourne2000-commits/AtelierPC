using System;
using System.Collections.Generic;
using System.Linq;

namespace AtelierPC.Core.Disks;

public sealed class SmartReport
{
	public string DeviceName { get; init; } = string.Empty;

	public string DeviceType { get; init; } = string.Empty;

	public string Protocol { get; init; } = string.Empty;

	public string? Model { get; init; }

	public string? Serial { get; init; }

	public string? Firmware { get; init; }

	public long CapacityBytes { get; init; }

	public int? RotationRate { get; init; }

	public bool? SmartPassed { get; init; }

	public int? TemperatureC { get; init; }

	public long? PowerOnHours { get; init; }

	public long? PowerCycles { get; init; }

	public IReadOnlyList<SmartAttribute> Attributes { get; init; } = Array.Empty<SmartAttribute>();

	public NvmeHealth? Nvme { get; init; }

	public int ExitStatus { get; init; }

	public IReadOnlyList<string> Messages { get; init; } = Array.Empty<string>();

	public bool IsNvme
	{
		get
		{
			if (!Protocol.Equals("NVMe", StringComparison.OrdinalIgnoreCase))
			{
				return (object)Nvme != null;
			}
			return true;
		}
	}

	public bool IsSsd
	{
		get
		{
			if (!IsNvme)
			{
				return RotationRate == 0;
			}
			return true;
		}
	}

	public string MediaLabel
	{
		get
		{
			if (IsNvme)
			{
				return "SSD NVMe";
			}
			int? rotationRate = RotationRate;
			if (!rotationRate.HasValue)
			{
				goto IL_0070;
			}
			int valueOrDefault = rotationRate.GetValueOrDefault();
			string result;
			if (valueOrDefault <= 0)
			{
				if (valueOrDefault != 0)
				{
					goto IL_0070;
				}
				result = "SSD SATA";
			}
			else
			{
				result = $"Disque dur {RotationRate} tr/min";
			}
			goto IL_0076;
			IL_0076:
			return result;
			IL_0070:
			result = "Disque";
			goto IL_0076;
		}
	}

	public SmartAttribute? Attribute(int id)
	{
		return Attributes.FirstOrDefault((SmartAttribute a) => a.Id == id);
	}
}
