using System;
using System.Runtime.InteropServices;
using AtelierPC.Core.Actions;
using Microsoft.Win32;

namespace AtelierPC.ViewModels;

public sealed class DesktopRow(DesktopIcon icon) : ObservableObject
{
    private const string Explorer = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer";

    private const string Key = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\HideDesktopIcons\\NewStartPanel";

    private string state = "Non disponible";

    public string Name => icon.Name;

    public bool Selected { get; set; }

    public string State
    {
        get
        {
            return state;
        }
        private set
        {
            Set(ref state, value, "State");
        }
    }

    public void Read()
    {
        try
        {
            using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\HideDesktopIcons\\NewStartPanel");
            using RegistryKey registryKey2 = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced");
            DesktopIcon desktopIcon = icon;
            object? value = registryKey?.GetValue(icon.Id);
            object obj = registryKey2?.GetValue("HideIcons");
            State = desktopIcon.State(value, obj is int && (int)obj == 1);
        }
        catch (Exception)
        {
            State = "Non disponible";
        }
    }

    public void Write(bool show)
    {
        using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\HideDesktopIcons\\NewStartPanel");
        int num = ((!show) ? 1 : 0);
        registryKey.SetValue(icon.Id, num, RegistryValueKind.DWord);
        if (!object.Equals(registryKey.GetValue(icon.Id), num))
        {
            throw new InvalidOperationException("Échec de relecture");
        }
    }

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int change, uint flags, nint a, nint b);

    public static void RefreshShell()
    {
        SHChangeNotify(134217728, 8192u, IntPtr.Zero, IntPtr.Zero);
    }
}
