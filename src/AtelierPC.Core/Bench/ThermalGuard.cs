using System;

namespace AtelierPC.Core.Bench;

public static class ThermalGuard
{
    public static bool Absolute(string name)
    {
        if (!name.Contains("TjMax", StringComparison.OrdinalIgnoreCase) && !name.Contains("marge", StringComparison.OrdinalIgnoreCase))
        {
            return !name.Contains("distance", StringComparison.OrdinalIgnoreCase);
        }
        return false;
    }

    public static bool IrisPackage(string adapter, string processor, string sensor)
    {
        bool flag = adapter.Trim().Equals("Intel(R) Iris(R) Xe Graphics", StringComparison.OrdinalIgnoreCase) && processor.Contains("Intel", StringComparison.OrdinalIgnoreCase) && processor.Contains("i5-1135G7", StringComparison.OrdinalIgnoreCase);
        if (flag)
        {
            bool flag2 = ((sensor == "Processeur (boîtier)" || sensor == "CPU Package") ? true : false);
            flag = flag2;
        }
        return flag;
    }

    public static int Adjust(int current, int target, double temp, int limit)
    {
        if (temp >= (double)limit)
        {
            return 0;
        }
        if (temp >= (double)(limit - 5))
        {
            return Math.Max(5, current / 2);
        }
        if (temp >= (double)(limit - 9))
        {
            return Math.Max(5, current - 5);
        }
        if (temp >= (double)(limit - 12))
        {
            return current;
        }
        return Math.Min(target, current + 5);
    }
}
