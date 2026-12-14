using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AtelierPC.Core.Bench;

public sealed class Stability
{
    public volatile int Ceiling = 100;

    public long Cycles;

    public long Passes;

    public long Errors;

    public long CheckedBytes;

    public long Frames;

    public volatile string LastError = "";

    public volatile string Phase = "";

    private const uint CpuReference = 3602313876u;

    public static int MemoryMiB(long available, string amount)
    {
        long num = Math.Min(available * 9 / 10, available - 2048);
        long num2;
        if (amount == "Maximum")
        {
            num2 = num;
        }
        else
        {
            if (amount.EndsWith('%'))
            {
                if (int.TryParse(amount.Substring(0, amount.Length - 1), out var result) && result >= 1 && result <= 90)
                {
                    num2 = Math.Min(num, available * result / 100);
                    goto IL_007f;
                }
            }
            num2 = ((!int.TryParse(amount, out var result2)) ? 0 : result2);
        }
        goto IL_007f;
        IL_007f:
        long num3 = num2;
        if (num3 < 16 || num3 > num)
        {
            throw new ArgumentException("RAM insuffisante ou quantité invalide (réserve de 2 Gio et 10 % minimum).");
        }
        return checked((int)num3);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static uint Mix(uint x)
    {
        x ^= x >> 16;
        x *= 2146121005;
        x ^= x >> 15;
        x *= 2221713035u;
        return x ^ (x >> 16);
    }

    public void Check(uint expected, uint actual, long offset, bool stop)
    {
        if (actual != expected)
        {
            Interlocked.Increment(ref Errors);
            LastError = $"Décalage {offset} octets · attendu {expected:X8} · lu {actual:X8}";
            if (stop)
            {
                throw new InvalidDataException(LastError);
            }
        }
    }

    public void Cpu(int load, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            int num = Math.Min(load, Ceiling);
            Stopwatch stopwatch = Stopwatch.StartNew();
            do
            {
                uint num2 = 1u;
                for (int i = 0; i < 10000; i++)
                {
                    num2 = Mix(num2);
                }
                Check(3602313876u, num2, 0L, stop: true);
                Interlocked.Increment(ref Cycles);
            }
            while (stopwatch.ElapsedMilliseconds < num && !token.IsCancellationRequested);
            if (num < 100)
            {
                token.WaitHandle.WaitOne(100 - num);
            }
        }
    }

    public void Memory(int mib, int passes, int load, int[] modes, bool stop, CancellationToken token)
    {
        if (mib < 1 || modes.Length == 0)
        {
            throw new ArgumentException("Choisir un algorithme RAM.");
        }
        uint[][] array = new uint[mib][];
        for (int i = 0; i < mib; i++)
        {
            token.ThrowIfCancellationRequested();
            array[i] = new uint[262144];
        }
        Stopwatch stopwatch = Stopwatch.StartNew();
        for (int j = 0; passes == 0 || j < passes; j++)
        {
            foreach (int num in modes)
            {
                int num2 = 0;
                while (true)
                {
                    int num3 = num2;
                    bool flag = (uint)(num - 2) <= 1u;
                    if (num3 >= ((!flag) ? 1 : 32))
                    {
                        break;
                    }
                    uint num4 = Mix((uint)(j + 123));
                    for (int l = 0; l < ((num == 4) ? 3 : 2); l++)
                    {
                        Phase = $"Motif {num + 1} · bit {num2} · " + ((l == 0) ? "écriture" : "vérification");
                        for (int m = 0; m < mib; m++)
                        {
                            token.ThrowIfCancellationRequested();
                            int num5 = ((l == 2) ? (mib - 1 - m) : m);
                            uint[] array2 = array[num5];
                            for (int n = 0; n < 262144; n++)
                            {
                                int num6;
                                if (num == 5)
                                {
                                    num6 = (int)((n * (num4 | 1) + num4) & 0x3FFFF);
                                }
                                else
                                {
                                    num6 = ((l == 2) ? (262143 - n) : n);
                                }
                                long num7 = (long)num5 * 262144L + num6;
                                uint num8 = num switch
                                {
                                    0 => ((num6 & 1) == 0) ? 2863311530u : 1431655765u, 
                                    2 => (uint)(1 << num2), 
                                    3 => (uint)(~(1 << num2)), 
                                    _ => Mix((uint)(int)num7 ^ Mix((uint)num5 + num4)), 
                                };
                                if (l == 0)
                                {
                                    array2[num6] = num8;
                                    continue;
                                }
                                Check((l == 2) ? (~num8) : num8, array2[num6], num7 * 4, stop);
                                if (num == 4 && l == 1)
                                {
                                    array2[num6] = ~num8;
                                }
                            }
                            if (l != 0)
                            {
                                Interlocked.Add(ref CheckedBytes, 1048576L);
                            }
                            int num9 = Math.Min(load, Ceiling);
                            if (num9 < 100 && stopwatch.ElapsedMilliseconds >= num9)
                            {
                                token.WaitHandle.WaitOne(100 - num9);
                                stopwatch.Restart();
                            }
                        }
                    }
                    num2++;
                }
            }
            Interlocked.Increment(ref Passes);
        }
    }
}
