using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace AtelierPC.Services;

public static class ExternalMonitor
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Physical
    {
        public nint Handle;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Name;
    }

    private delegate bool Callback(nint monitor, nint dc, nint rect, nint data);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(nint dc, nint rect, Callback callback, nint data);

    [DllImport("dxva2.dll")]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(nint h, out uint count);

    [DllImport("dxva2.dll")]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(nint h, uint count, [Out] Physical[] items);

    [DllImport("dxva2.dll")]
    private static extern bool DestroyPhysicalMonitors(uint count, Physical[] items);

    [DllImport("dxva2.dll")]
    private static extern bool GetMonitorBrightness(nint h, out uint min, out uint current, out uint max);

    [DllImport("dxva2.dll")]
    private static extern bool SetMonitorBrightness(nint h, uint value);

    public static List<(string Name, int Value)> Scan(string? target = null, int percent = 50)
    {
        List<(string, int)> list = new List<(string, int)>();
        bool flag = false;
        int num = 0;
        List<nint> monitors = new List<nint>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (nint h, nint dc, nint r, nint d) =>
        {
            monitors.Add(h);
            return true;
        }, IntPtr.Zero);
        foreach (nint item in monitors)
        {
            bool flag2 = !GetNumberOfPhysicalMonitorsFromHMONITOR(item, out var count);
            if (!flag2)
            {
                bool flag3 = ((count > 32 || count == 0) ? true : false);
                flag2 = flag3;
            }
            if (flag2)
            {
                continue;
            }
            Physical[] array = new Physical[count];
            if (!GetPhysicalMonitorsFromHMONITOR(item, count, array))
            {
                continue;
            }
            try
            {
                Physical[] array2 = array;
                for (int num2 = 0; num2 < array2.Length; num2++)
                {
                    Physical physical = array2[num2];
                    string text = $"DDC/CI {++num} · {physical.Name}";
                    if (!GetMonitorBrightness(physical.Handle, out var min, out var current2, out var max) || max <= min)
                    {
                        continue;
                    }
                    if (target == text)
                    {
                        if (!SetMonitorBrightness(physical.Handle, min + (uint)((double)((max - min) * Math.Clamp(percent, 5, 100)) / 100.0)) || !GetMonitorBrightness(physical.Handle, out min, out current2, out max) || max <= min)
                        {
                            throw new InvalidOperationException("Luminosité non confirmée.");
                        }
                        flag = true;
                    }
                    list.Add((text, (int)Math.Round((double)(current2 - min) * 100.0 / (double)(max - min))));
                }
            }
            finally
            {
                DestroyPhysicalMonitors(count, array);
            }
        }
        if (target != null && !flag)
        {
            throw new InvalidOperationException("Écran non disponible. Relancez la détection.");
        }
        return list;
    }
}
