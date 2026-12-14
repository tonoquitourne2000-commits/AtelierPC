using System;

namespace AtelierPC.Core.Disks;

public record DrivePoint(DateTimeOffset Date, DiskHealth State, int? Celsius, int? Life, double? Written, long? Hours, long? Media, long? Reallocated, long? Pending, long? Uncorrectable, long? Link, long? Unsafe)
{
    public static DrivePoint From(DiskHealthEntry e, DateTimeOffset date)
    {
        SmartReport smart = e.Smart;
        var nvme = smart.Nvme;
        return new DrivePoint(date, e.Evaluation.Health, smart.TemperatureC, e.Evaluation.LifePercent, e.Evaluation.TerabytesWritten, smart.PowerOnHours, nvme is not null && nvme.Has("media_errors") ? nvme.MediaErrors : null, smart.Attribute(5)?.Raw, smart.Attribute(197)?.Raw, smart.Attribute(198)?.Raw, smart.Attribute(199)?.Raw, nvme is not null && nvme.Has("unsafe_shutdowns") ? nvme.UnsafeShutdowns : null);
    }

    public string Describe()
    {
        return $"{Date:dd/MM/yyyy HH:mm:ss} · {SmartEvaluator.Label(State)} · {Celsius?.ToString() ?? "—"} °C · endurance {Life?.ToString() ?? "—"} % · {Written?.ToString("N3") ?? "—"} To écrits · {Hours?.ToString() ?? "—"} h";
    }
}
