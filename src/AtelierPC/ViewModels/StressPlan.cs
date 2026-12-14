using AtelierPC.Services;

namespace AtelierPC.ViewModels;

public record StressPlan(bool Cpu, bool Ram, AdapterChoice? Gpu, bool Video, int Minutes, int Load, int Core, string Amount, int Passes, int[] Patterns, bool Stop, int Limit, string? ReadFile);
