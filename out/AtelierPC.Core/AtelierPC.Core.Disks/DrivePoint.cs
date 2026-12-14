using System;

namespace AtelierPC.Core.Disks;

public record DrivePoint(DateTimeOffset Date, DiskHealth State, int? Celsius, int? Life, double? Written, long? Hours, long? Media, long? Reallocated, long? Pending, long? Uncorrectable, long? Link, long? Unsafe)
{
	public static DrivePoint From(DiskHealthEntry e, DateTimeOffset date)
	{
		SmartReport smart = e.Smart;
		NvmeHealth nvme = smart.Nvme;
		return new DrivePoint(date, e.Evaluation.Health, smart.TemperatureC, e.Evaluation.LifePercent, e.Evaluation.TerabytesWritten, smart.PowerOnHours, ((object)nvme != null && nvme.Has("media_errors")) ? new long?(nvme.MediaErrors) : ((long?)null), smart.Attribute(5)?.Raw, smart.Attribute(197)?.Raw, smart.Attribute(198)?.Raw, smart.Attribute(199)?.Raw, ((object)nvme != null && nvme.Has("unsafe_shutdowns")) ? new long?(nvme.UnsafeShutdowns) : ((long?)null));
	}

	public string Describe()
	{
		return $"{Date:dd/MM/yyyy HH:mm:ss} · {SmartEvaluator.Label(State)} · {Celsius?.ToString() ?? "—"} °C · endurance {Life?.ToString() ?? "—"} % · {Written?.ToString("N3") ?? "—"} To écrits · {Hours?.ToString() ?? "—"} h";
	}
}
