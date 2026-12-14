using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;
using SharpGen.Runtime;
using Vortice.D3DCompiler;
using Vortice.DXGI;
using Vortice.Direct3D;
using Vortice.Direct3D11;

namespace AtelierPC.Services;

public static class GpuBenchmark
{
	public const string BenchId = "test-carte-graphique";

	public const string StressId = "charge-carte-graphique";

	public const double AbortTemperatureC = 92.0;

	private const int GroupSize = 256;

	private const int Groups = 4096;

	private const double FlopsPerIteration = 64.0;

	private const string Shader = "RWStructuredBuffer<float4> Result : register(u0);\ncbuffer Params : register(b0) { uint Iterations; float Seed; uint Pad0; uint Pad1; };\n[numthreads(256, 1, 1)]\nvoid main(uint3 id : SV_DispatchThreadID)\n{\n    float4 a = float4(id.x * 1e-7 + Seed, 0.5, 0.25, 0.125);\n    float4 b = a.yzwx; float4 c = a.zwxy; float4 d = a.wxyz;\n    const float4 m = float4(0.99991, 0.99993, 0.99995, 0.99997);\n    const float4 k = float4(0.00011, 0.00013, 0.00017, 0.00019);\n    [loop] for (uint i = 0; i < Iterations; i++)\n    {\n        a = mad(a, m, k); b = mad(b, m, k); c = mad(c, m, k); d = mad(d, m, k);\n        a = mad(a, m, k); b = mad(b, m, k); c = mad(c, m, k); d = mad(d, m, k);\n    }\n    float4 r = a + b + c + d;\n    // Écriture conditionnelle : empêche le compilateur de supprimer le calcul.\n    if (r.x == 12345.678) Result[0] = r;\n}";

	public static IEnumerable<ActionDefinition> Create(Func<SensorService> sensors)
	{
		yield return new ActionDefinition
		{
			Id = "test-carte-graphique",
			Title = "Test de la carte graphique",
			Description = "Mesure la puissance de calcul de la carte graphique (DirectX 11) pendant 20 secondes.",
			Page = AppPage.Tests,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Lancer",
			Cancellable = true,
			EstimatedDuration = "20 s",
			Run = (ActionContext ctx) => RunAsync(ctx, sensors(), TimeSpan.FromSeconds(20L), stress: false)
		};
		yield return new ActionDefinition
		{
			Id = "charge-carte-graphique",
			Title = "Test de charge de la carte graphique",
			Description = "Fait travailler la carte graphique à pleine charge pour vérifier sa stabilité et son refroidissement. S'arrête automatiquement au-delà de 92 °C.",
			Page = AppPage.Tests,
			Risk = RiskLevel.SansRisque,
			RunLabel = "Lancer",
			Cancellable = true,
			HiddenFromCards = true,
			Confirmation = "La carte graphique va chauffer et ses ventilateurs accélérer. Vérifiez qu'ils tournent. Lancer le test de charge ?",
			Run = (ActionContext ctx) => RunAsync(ctx, sensors(), TimeSpan.FromMinutes(Math.Clamp(ctx.Inputs.DurationMinutes ?? 5, 1, 30)), stress: true)
		};
	}

	private static IDXGIAdapter1? BestAdapter(IDXGIFactory1 factory)
	{
		IDXGIAdapter1 iDXGIAdapter = null;
		ulong num = 0uL;
		IDXGIAdapter1 adapterOut;
		for (uint num2 = 0u; factory.EnumAdapters1(num2, out adapterOut).Success; num2++)
		{
			AdapterDescription1 description = adapterOut.Description1;
			ulong num3 = description.DedicatedVideoMemory;
			if ((description.Flags & AdapterFlags.Software) != 0 || ((object)iDXGIAdapter != null && num3 <= num))
			{
				adapterOut.Dispose();
				continue;
			}
			iDXGIAdapter?.Dispose();
			iDXGIAdapter = adapterOut;
			num = num3;
		}
		return iDXGIAdapter;
	}

	public static async Task<ActionResult> RunAsync(ActionContext ctx, SensorService sensors, TimeSpan duration, bool stress)
	{
		if (stress)
		{
			if (!(await sensors.EnsureOpenAsync().ConfigureAwait(continueOnCapturedContext: false)))
			{
				return ActionResult.Failed("Capteurs indisponibles.");
			}
			await Task.Run((Func<IReadOnlyList<SensorSample>>)sensors.Read, ctx.Token).ConfigureAwait(continueOnCapturedContext: false);
			double? gpuTemperature = sensors.GpuTemperature;
			if ((!gpuTemperature.HasValue || gpuTemperature.GetValueOrDefault() >= 92.0) ? true : false)
			{
				return ActionResult.Failed("Température GPU indisponible ou excessive.");
			}
		}
		ctx.Step(stress ? $"Test de charge de la carte graphique ({duration.TotalMinutes:0} min)" : "Test de la carte graphique", 0.0);
		try
		{
			return await Task.Run(() => Run(ctx, sensors, duration, stress), ctx.Token).ConfigureAwait(continueOnCapturedContext: false);
		}
		catch (OperationCanceledException)
		{
			throw;
		}
		catch (Exception ex2) when ((ex2 is DllNotFoundException || ex2 is EntryPointNotFoundException) ? true : false)
		{
			return ActionResult.Failed("DirectX 11 n'est pas disponible sur ce poste (" + ex2.Message + ").");
		}
		catch (Exception ex3)
		{
			return ActionResult.Failed("Le test de la carte graphique a échoué : " + ex3.Message + " Si l'écran a clignoté, le pilote graphique a cessé de répondre : réinstaller le pilote du fabricant puis refaire le test.");
		}
	}

	private static ActionResult Run(ActionContext ctx, SensorService sensors, TimeSpan duration, bool stress)
	{
		using IDXGIFactory1 factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
		using IDXGIAdapter1 iDXGIAdapter = BestAdapter(factory);
		if ((object)iDXGIAdapter == null)
		{
			return ActionResult.Failed("Aucune carte graphique matérielle compatible DirectX 11 n'a été trouvée.");
		}
		string text = iDXGIAdapter.Description1.Description.Trim();
		ctx.Info("Carte graphique testée : " + text);
		FeatureLevel[] featureLevels = new FeatureLevel[2]
		{
			FeatureLevel.Level_11_1,
			FeatureLevel.Level_11_0
		};
		Result result = D3D11.D3D11CreateDevice(iDXGIAdapter, DriverType.Unknown, DeviceCreationFlags.None, featureLevels, out ID3D11Device device, out FeatureLevel _, out ID3D11DeviceContext context);
		if (result.Failure || (object)device == null || (object)context == null)
		{
			return ActionResult.Failed($"Impossible d'initialiser DirectX 11 sur {text} (code 0x{result.Code:X8}).");
		}
		using (device)
		{
			using (context)
			{
				ReadOnlyMemory<byte> readOnlyMemory = Compiler.Compile("RWStructuredBuffer<float4> Result : register(u0);\ncbuffer Params : register(b0) { uint Iterations; float Seed; uint Pad0; uint Pad1; };\n[numthreads(256, 1, 1)]\nvoid main(uint3 id : SV_DispatchThreadID)\n{\n    float4 a = float4(id.x * 1e-7 + Seed, 0.5, 0.25, 0.125);\n    float4 b = a.yzwx; float4 c = a.zwxy; float4 d = a.wxyz;\n    const float4 m = float4(0.99991, 0.99993, 0.99995, 0.99997);\n    const float4 k = float4(0.00011, 0.00013, 0.00017, 0.00019);\n    [loop] for (uint i = 0; i < Iterations; i++)\n    {\n        a = mad(a, m, k); b = mad(b, m, k); c = mad(c, m, k); d = mad(d, m, k);\n        a = mad(a, m, k); b = mad(b, m, k); c = mad(c, m, k); d = mad(d, m, k);\n    }\n    float4 r = a + b + c + d;\n    // Écriture conditionnelle : empêche le compilateur de supprimer le calcul.\n    if (r.x == 12345.678) Result[0] = r;\n}", "main", "atelierpc_gpu.hlsl", "cs_5_0", ShaderFlags.OptimizationLevel3);
				ID3D11Buffer result2;
				ID3D11Buffer staging;
				ID3D11Buffer constants;
				using (ID3D11ComputeShader computeShader = device.CreateComputeShader(readOnlyMemory.Span))
				{
					result2 = device.CreateBuffer(new BufferDescription(16u, BindFlags.UnorderedAccess, ResourceUsage.Default, CpuAccessFlags.None, ResourceOptionFlags.BufferStructured, 16u));
					try
					{
						using ID3D11UnorderedAccessView unorderedAccessView = device.CreateUnorderedAccessView(result2);
						staging = device.CreateBuffer(new BufferDescription(16u, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read, ResourceOptionFlags.BufferStructured, 16u));
						try
						{
							constants = device.CreateBuffer(new BufferDescription(16u, BindFlags.ConstantBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write));
							try
							{
								context.CSSetShader(computeShader);
								context.CSSetUnorderedAccessView(0u, unorderedAccessView);
								context.CSSetConstantBuffer(0u, constants);
								uint num = 16u;
								double num2 = Pass(num);
								while (num2 < 0.03 && num < 1048576)
								{
									num *= 2;
									num2 = Pass(num);
								}
								num = (uint)Math.Clamp((double)num * (0.06 / Math.Max(num2, 0.0001)), 16.0, 4194304.0);
								double num3 = 1048576.0 * (double)num * 64.0;
								double num4 = 0.0;
								double num5 = 0.0;
								double num6 = 0.0;
								double num7 = 0.0;
								Stopwatch stopwatch = Stopwatch.StartNew();
								Stopwatch stopwatch2 = Stopwatch.StartNew();
								Stopwatch stopwatch3 = Stopwatch.StartNew();
								string text2 = null;
								while (stopwatch.Elapsed < duration)
								{
									ctx.Token.ThrowIfCancellationRequested();
									double num8 = Pass(num);
									num4 += num3;
									num5 += num8;
									num6 = Math.Max(num6, num3 / num8 / 1000000000.0);
									if (stopwatch2.ElapsedMilliseconds >= 1000)
									{
										stopwatch2.Restart();
										try
										{
											sensors.Read();
										}
										catch (Exception) when (!stress)
										{
										}
										if (stress && !sensors.GpuTemperature.HasValue)
										{
											text2 = "Perte de la température GPU.";
											break;
										}
										double? gpuTemperature = sensors.GpuTemperature;
										if (gpuTemperature.HasValue)
										{
											double valueOrDefault = gpuTemperature.GetValueOrDefault();
											num7 = Math.Max(num7, valueOrDefault);
											if (valueOrDefault >= 92.0)
											{
												text2 = $"Test arrêté : la carte graphique a atteint {valueOrDefault:0} °C.";
												break;
											}
										}
									}
									if (stopwatch3.ElapsedMilliseconds >= 500)
									{
										stopwatch3.Restart();
										double? gpuTemperature = sensors.GpuTemperature;
										string text3;
										if (gpuTemperature.HasValue)
										{
											double valueOrDefault2 = gpuTemperature.GetValueOrDefault();
											text3 = $" · {valueOrDefault2:0} °C";
										}
										else
										{
											text3 = string.Empty;
										}
										string value = text3;
										ctx.Progress?.Report(new ProgressInfo($"{text} · {num4 / Math.Max(num5, 1E-06) / 1000000000.0:0} GFLOPS{value}", Math.Min(100.0, stopwatch.Elapsed / duration * 100.0)));
									}
								}
								double num9 = ((num5 > 0.0) ? (num4 / num5 / 1000000000.0) : 0.0);
								GpuBenchResult r = new GpuBenchResult
								{
									Date = DateTime.Now,
									Adapter = text,
									Gflops = Math.Round(num9),
									MaxTemperatureC = ((num7 > 0.0) ? new double?(Math.Round(num7)) : ((double?)null))
								};
								if (text2 != null)
								{
									return ActionResult.Failed(text2);
								}
								new BenchStore(ctx.Paths).Update(ctx.MachineName, (BenchResults b) =>
								{
									b.Gpu = r;
								});
								string value2 = ((num7 > 0.0) ? $", {num7:0} °C au maximum" : " (température non lue)");
								string text4 = (stress ? $"{text} : stable pendant {stopwatch.Elapsed.TotalMinutes:0.#} min à {num9:0} GFLOPS{value2}." : $"{text} : {num9:0} GFLOPS (pointe {num6:0}){value2}.");
								ctx.Ok(text4);
								ActionResult actionResult = ((num7 >= 85.0) ? ActionResult.Warning(text4 + " Température élevée : vérifier le refroidissement.") : ActionResult.Ok(text4));
								return actionResult with
								{
									Data = r
								};
							}
							finally
							{
								if ((object)constants != null)
								{
									((IDisposable)constants).Dispose();
								}
							}
						}
						finally
						{
							if ((object)staging != null)
							{
								((IDisposable)staging).Dispose();
							}
						}
					}
					finally
					{
						if ((object)result2 != null)
						{
							((IDisposable)result2).Dispose();
						}
					}
				}
				unsafe double Pass(uint iterations)
				{
					uint* dataPointer = (uint*)context.Map(constants, 0u, MapMode.WriteDiscard).DataPointer;
					*dataPointer = iterations;
					*(float*)(dataPointer + 1) = 0.001f;
					dataPointer[2] = 0u;
					dataPointer[3] = 0u;
					context.Unmap(constants, 0u);
					Stopwatch stopwatch4 = Stopwatch.StartNew();
					context.Dispatch(4096u, 1u, 1u);
					context.CopyResource(staging, result2);
					context.Map(staging, 0u, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
					context.Unmap(staging, 0u);
					return stopwatch4.Elapsed.TotalSeconds;
				}
			}
		}
	}
}
