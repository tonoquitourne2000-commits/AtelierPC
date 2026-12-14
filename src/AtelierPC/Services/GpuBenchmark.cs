using System.Diagnostics;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace AtelierPC.Services;

/// <summary>
/// Test de la carte graphique par Direct3D 11 (shader de calcul) : mesure de la puissance de calcul
/// et test de charge avec surveillance de la température. Fonctionne sur toutes les cartes compatibles DirectX 11.
/// </summary>
public static class GpuBenchmark
{
    public const string BenchId = "test-carte-graphique";
    public const string StressId = "charge-carte-graphique";
    /// <summary>Le test de charge s'arrête au-delà de cette température.</summary>
    public const double AbortTemperatureC = 92;

    private const int GroupSize = 256;
    private const int Groups = 4096;
    /// <summary>Opérations par tour de boucle et par fil : 8 multiplications-additions sur 4 composantes = 64.</summary>
    private const double FlopsPerIteration = 64;

    private const string Shader = """
        RWStructuredBuffer<float4> Result : register(u0);
        cbuffer Params : register(b0) { uint Iterations; float Seed; uint Pad0; uint Pad1; };
        [numthreads(256, 1, 1)]
        void main(uint3 id : SV_DispatchThreadID)
        {
            float4 a = float4(id.x * 1e-7 + Seed, 0.5, 0.25, 0.125);
            float4 b = a.yzwx; float4 c = a.zwxy; float4 d = a.wxyz;
            const float4 m = float4(0.99991, 0.99993, 0.99995, 0.99997);
            const float4 k = float4(0.00011, 0.00013, 0.00017, 0.00019);
            [loop] for (uint i = 0; i < Iterations; i++)
            {
                a = mad(a, m, k); b = mad(b, m, k); c = mad(c, m, k); d = mad(d, m, k);
                a = mad(a, m, k); b = mad(b, m, k); c = mad(c, m, k); d = mad(d, m, k);
            }
            float4 r = a + b + c + d;
            // Écriture conditionnelle : empêche le compilateur de supprimer le calcul.
            if (r.x == 12345.678) Result[0] = r;
        }
        """;

    public static IEnumerable<ActionDefinition> Create(Func<SensorService> sensors)
    {
        yield return new ActionDefinition
        {
            Id = BenchId,
            Title = "Test de la carte graphique",
            Description = "Mesure la puissance de calcul de la carte graphique (DirectX 11) pendant 20 secondes.",
            Page = AppPage.Tests,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Lancer",
            Cancellable = true,
            EstimatedDuration = "20 s",
            Run = ctx => RunAsync(ctx, sensors(), TimeSpan.FromSeconds(20), stress: false),
        };
        yield return new ActionDefinition
        {
            Id = StressId,
            Title = "Test de charge de la carte graphique",
            Description = "Fait travailler la carte graphique à pleine charge pour vérifier sa stabilité et son refroidissement. S'arrête automatiquement au-delà de 92 °C.",
            Page = AppPage.Tests,
            Risk = RiskLevel.SansRisque,
            RunLabel = "Lancer",
            Cancellable = true,
            HiddenFromCards = true,
            Confirmation = "La carte graphique va chauffer et ses ventilateurs accélérer. Vérifiez qu'ils tournent. Lancer le test de charge ?",
            Run = ctx => RunAsync(ctx, sensors(), TimeSpan.FromMinutes(Math.Clamp(ctx.Inputs.DurationMinutes ?? 5, 1, 30)), stress: true),
        };
    }

    private static IDXGIAdapter1? BestAdapter(IDXGIFactory1 factory)
    {
        IDXGIAdapter1? best = null;
        ulong bestMemory = 0;
        for (uint i = 0; factory.EnumAdapters1(i, out var adapter).Success; i++)
        {
            var desc = adapter.Description1;
            ulong mem = (ulong)desc.DedicatedVideoMemory;
            if ((desc.Flags & AdapterFlags.Software) != 0 || (best is not null && mem <= bestMemory))
            {
                adapter.Dispose();
                continue;
            }
            best?.Dispose();
            best = adapter;
            bestMemory = mem;
        }
        return best;
    }

    public static async Task<ActionResult> RunAsync(ActionContext ctx, SensorService sensors, TimeSpan duration, bool stress)
    {
        if (stress)
        {
            // Un test de charge sans surveillance de température ferait courir un risque inutile au matériel.
            if (!await sensors.EnsureOpenAsync().ConfigureAwait(false))
                return ActionResult.Failed("Capteurs indisponibles : test de charge non lancé (la température de la carte doit être surveillée).");
            await Task.Run(() => sensors.Read(), ctx.Token).ConfigureAwait(false);
            if (sensors.GpuTemperature is not double t)
                return ActionResult.Failed("Température de la carte graphique non lisible : test de charge non lancé. La mesure de performance simple reste disponible.");
            if (t >= AbortTemperatureC)
                return ActionResult.Failed($"La carte graphique est déjà à {t:0} °C au repos : test de charge non lancé, vérifier le refroidissement.");
        }
        ctx.Step(stress ? $"Test de charge de la carte graphique ({duration.TotalMinutes:0} min)" : "Test de la carte graphique", 0);
        try
        {
            return await Task.Run(() => Run(ctx, sensors, duration, stress), ctx.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return ActionResult.Failed($"DirectX 11 n'est pas disponible sur ce poste ({ex.Message}).");
        }
        catch (Exception ex)
        {
            // Carte qui « décroche » (réinitialisation du pilote), shader refusé, mémoire insuffisante…
            return ActionResult.Failed($"Le test de la carte graphique a échoué : {ex.Message} Si l'écran a clignoté, le pilote graphique a cessé de répondre : réinstaller le pilote du fabricant puis refaire le test.");
        }
    }

    private static ActionResult Run(ActionContext ctx, SensorService sensors, TimeSpan duration, bool stress)
    {
        using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        using var adapter = BestAdapter(factory);
        if (adapter is null) return ActionResult.Failed("Aucune carte graphique matérielle compatible DirectX 11 n'a été trouvée.");
        var name = adapter.Description1.Description.Trim();
        ctx.Info($"Carte graphique testée : {name}");

        var levels = new[] { FeatureLevel.Level_11_1, FeatureLevel.Level_11_0 };
        var hr = D3D11.D3D11CreateDevice(adapter, DriverType.Unknown, DeviceCreationFlags.None, levels, out ID3D11Device device, out FeatureLevel _, out ID3D11DeviceContext context);
        if (hr.Failure || device is null || context is null)
            return ActionResult.Failed($"Impossible d'initialiser DirectX 11 sur {name} (code 0x{hr.Code:X8}).");

        using (device)
        using (context)
        {
            var bytecode = Compiler.Compile(Shader, "main", "atelierpc_gpu.hlsl", "cs_5_0", ShaderFlags.OptimizationLevel3);
            using var shader = device.CreateComputeShader(bytecode.Span);
            using var result = device.CreateBuffer(new BufferDescription(16, BindFlags.UnorderedAccess, ResourceUsage.Default, CpuAccessFlags.None, ResourceOptionFlags.BufferStructured, 16));
            using var uav = device.CreateUnorderedAccessView(result);
            using var staging = device.CreateBuffer(new BufferDescription(16, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read, ResourceOptionFlags.BufferStructured, 16));
            using var constants = device.CreateBuffer(new BufferDescription(16, BindFlags.ConstantBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write));

            context.CSSetShader(shader);
            context.CSSetUnorderedAccessView(0, uav);
            context.CSSetConstantBuffer(0, constants);

            // Un passage : calcul puis copie d'un petit résultat, dont la lecture attend la fin du calcul.
            double Pass(uint iterations)
            {
                var map = context.Map(constants, 0, MapMode.WriteDiscard);
                unsafe
                {
                    var p = (uint*)map.DataPointer;
                    p[0] = iterations;
                    ((float*)p)[1] = 0.001f;
                    p[2] = 0; p[3] = 0;
                }
                context.Unmap(constants, 0);
                var sw = Stopwatch.StartNew();
                context.Dispatch(Groups, 1, 1);
                context.CopyResource(staging, result);
                context.Map(staging, 0, MapMode.Read);
                context.Unmap(staging, 0);
                return sw.Elapsed.TotalSeconds;
            }

            // Calibrage : chaque passage doit durer ~60 ms (bien en dessous du délai de 2 s
            // au-delà duquel Windows réinitialise un pilote graphique bloqué).
            uint iter = 16;
            double t = Pass(iter);
            while (t < 0.03 && iter < 1u << 20)
            {
                iter *= 2;
                t = Pass(iter);
            }
            iter = (uint)Math.Clamp(iter * (0.06 / Math.Max(t, 1e-4)), 16, 1u << 22);

            double flopsPerPass = (double)GroupSize * Groups * iter * FlopsPerIteration;
            double totalFlops = 0, totalTime = 0, best = 0;
            double maxTemp = 0;
            var all = Stopwatch.StartNew();
            var lastSensor = Stopwatch.StartNew();
            var lastReport = Stopwatch.StartNew();
            string? abort = null;

            while (all.Elapsed < duration)
            {
                ctx.Token.ThrowIfCancellationRequested();
                double dt = Pass(iter);
                totalFlops += flopsPerPass;
                totalTime += dt;
                best = Math.Max(best, flopsPerPass / dt / 1e9);

                if (lastSensor.ElapsedMilliseconds >= 1000)
                {
                    lastSensor.Restart();
                    try { sensors.Read(); } catch (Exception) when (!stress) { }
                    if (sensors.GpuTemperature is double g)
                    {
                        maxTemp = Math.Max(maxTemp, g);
                        // Sécurité dans les deux modes : arrêt immédiat au-delà du seuil.
                        if (g >= AbortTemperatureC) { abort = $"Test arrêté : la carte graphique a atteint {g:0} °C."; break; }
                    }
                    else if (stress)
                    {
                        abort = "Test arrêté : la température de la carte graphique n'est plus lisible.";
                        break;
                    }
                }
                if (lastReport.ElapsedMilliseconds >= 500)
                {
                    lastReport.Restart();
                    var temp = sensors.GpuTemperature is double gt ? $" · {gt:0} °C" : string.Empty;
                    ctx.Progress?.Report(new ProgressInfo($"{name} · {totalFlops / Math.Max(totalTime, 1e-6) / 1e9:0} GFLOPS{temp}", Math.Min(100, all.Elapsed / duration * 100)));
                }
            }

            double gflops = totalTime > 0 ? totalFlops / totalTime / 1e9 : 0;
            var r = new GpuBenchResult { Date = DateTime.Now, Adapter = name, Gflops = Math.Round(gflops), MaxTemperatureC = maxTemp > 0 ? Math.Round(maxTemp) : null };
            new BenchStore(ctx.Paths).Update(ctx.MachineName, b => b.Gpu = r);

            var tempText = maxTemp > 0 ? $", {maxTemp:0} °C au maximum" : " (température non lue)";
            if (abort is not null)
            {
                ctx.Error(abort);
                return ActionResult.Warning($"{abort} Refroidissement insuffisant : nettoyer les ventilateurs et radiateurs de la carte.") with { Data = r };
            }
            var msg = stress
                ? $"{name} : aucun plantage ni décrochage du pilote pendant {all.Elapsed.TotalMinutes:0.#} min à {gflops:0} GFLOPS{tempText}. Pour vérifier aussi les résultats de calcul, utiliser le test de stabilité vérifié."
                : $"{name} : {gflops:0} GFLOPS (pointe {best:0}){tempText}.";
            ctx.Ok(msg);
            return (maxTemp >= 85 ? ActionResult.Warning(msg + " Température élevée : vérifier le refroidissement.") : ActionResult.Ok(msg)) with { Data = r };
        }
    }
}
