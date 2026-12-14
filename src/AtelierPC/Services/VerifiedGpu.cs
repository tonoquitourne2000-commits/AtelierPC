using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using AtelierPC.Core.Bench;
using Vortice.D3DCompiler;
using Vortice.DXGI;
using Vortice.Direct3D;
using Vortice.Direct3D11;

namespace AtelierPC.Services;

public static class VerifiedGpu
{
    public static List<AdapterChoice> List()
    {
        using IDXGIFactory1 iDXGIFactory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        List<AdapterChoice> list = new List<AdapterChoice>();
        IDXGIAdapter1 adapterOut;
        for (uint num = 0u; iDXGIFactory.EnumAdapters1(num, out adapterOut).Success; num++)
        {
            using (adapterOut)
            {
                if ((adapterOut.Description1.Flags & AdapterFlags.Software) == 0)
                {
                    list.Add(new AdapterChoice(num, adapterOut.Description1.Description.Trim()));
                }
            }
        }
        return list;
    }

    public unsafe static void Run(AdapterChoice pick, bool large, Stability state, CancellationToken token)
    {
        using IDXGIFactory1 iDXGIFactory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        iDXGIFactory.EnumAdapters1(pick.Index, out var adapterOut).CheckError();
        using IDXGIAdapter1 iDXGIAdapter = adapterOut;
        if (iDXGIAdapter.Description1.Description.Trim() != pick.Label)
        {
            throw new InvalidOperationException("GPU changé.");
        }
        D3D11.D3D11CreateDevice(iDXGIAdapter, DriverType.Unknown, DeviceCreationFlags.None, new FeatureLevel[1] { FeatureLevel.Level_11_0 }, out ID3D11Device device, out FeatureLevel _, out ID3D11DeviceContext immediateContext).CheckError();
        using (device)
        {
            using (immediateContext)
            {
                uint num = (large ? 33554432u : 1048576u);
                ReadOnlyMemory<byte> readOnlyMemory = Compiler.Compile("RWStructuredBuffer<uint> outputData : register(u0);\ncbuffer Params : register(b0) { uint seed; };\n[numthreads(256,1,1)]\nvoid main(uint3 id : SV_DispatchThreadID) {\n    uint x=id.x^seed;\n    x^=x>>16; x*=0x7feb352du; x^=x>>15; x*=0x846ca68bu;\n    outputData[id.x]=x^(x>>16);\n}", "main", "verify.hlsl", "cs_5_0", ShaderFlags.OptimizationLevel3);
                using ID3D11ComputeShader computeShader = device.CreateComputeShader(readOnlyMemory.Span);
                using ID3D11Buffer iD3D11Buffer = device.CreateBuffer(new BufferDescription(num, BindFlags.UnorderedAccess, ResourceUsage.Default, CpuAccessFlags.None, ResourceOptionFlags.BufferStructured, 4u));
                using ID3D11UnorderedAccessView unorderedAccessView = device.CreateUnorderedAccessView(iD3D11Buffer);
                using ID3D11Buffer iD3D11Buffer2 = device.CreateBuffer(new BufferDescription(num, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read));
                using ID3D11Buffer iD3D11Buffer3 = device.CreateBuffer(new BufferDescription(16u, BindFlags.ConstantBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write));
                immediateContext.CSSetShader(computeShader);
                immediateContext.CSSetUnorderedAccessView(0u, unorderedAccessView);
                immediateContext.CSSetConstantBuffer(0u, iD3D11Buffer3);
                uint num2 = 1u;
                while (!token.IsCancellationRequested)
                {
                    Stopwatch stopwatch = Stopwatch.StartNew();
                    uint num3 = Stability.Mix(num2);
                    *(uint*)immediateContext.Map(iD3D11Buffer3, 0u, MapMode.WriteDiscard).DataPointer = num3;
                    immediateContext.Unmap(iD3D11Buffer3, 0u);
                    immediateContext.Dispatch(num / 1024, 1u, 1u);
                    immediateContext.CopyResource(iD3D11Buffer2, iD3D11Buffer);
                    uint* dataPointer = (uint*)immediateContext.Map(iD3D11Buffer2, 0u, MapMode.Read, Vortice.Direct3D11.MapFlags.None).DataPointer;
                    try
                    {
                        for (uint num4 = 0u; num4 < num / 4; num4++)
                        {
                            if ((num4 & 0xFFFF) == 0)
                            {
                                token.ThrowIfCancellationRequested();
                            }
                            state.Check(Stability.Mix(num4 ^ num3), dataPointer[num4], num4 * 4, stop: true);
                        }
                    }
                    finally
                    {
                        immediateContext.Unmap(iD3D11Buffer2, 0u);
                    }
                    Interlocked.Increment(ref state.Frames);
                    int ceiling = state.Ceiling;
                    if (ceiling < 100)
                    {
                        token.WaitHandle.WaitOne((int)Math.Clamp(stopwatch.Elapsed.TotalMilliseconds * (double)(100 - ceiling) / (double)ceiling, 1.0, 1000.0));
                    }
                    num2++;
                }
            }
        }
    }
}
