namespace AtelierPC.Services;

public sealed record SensorSample(string Id, string Hardware, string HardwareKind, string Name, string Type, float? Value, float? Min, float? Max);
