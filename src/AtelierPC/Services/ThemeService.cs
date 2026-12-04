using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using AtelierPC.Core.Config;

namespace AtelierPC.Services;

/// <summary>Bascule entre les thèmes Sombre et Clair, y compris la barre de titre Windows.</summary>
public static class ThemeService
{
    public static ThemeChoice Current { get; private set; } = ThemeChoice.Sombre;

    public static void Apply(ThemeChoice theme)
    {
        Current = theme;
        var uri = new Uri(theme == ThemeChoice.Clair ? "Themes/Light.xaml" : "Themes/Dark.xaml", UriKind.Relative);
        var dict = new ResourceDictionary { Source = uri };
        var merged = Application.Current.Resources.MergedDictionaries;
        // Index 0 : dictionnaire de couleurs (voir App.xaml).
        if (merged.Count > 0) merged[0] = dict; else merged.Add(dict);

        foreach (Window w in Application.Current.Windows) ApplyTitleBar(w);
    }

    /// <summary>Barre de titre sombre ou claire selon le thème (Windows 10 2004+ et Windows 11).</summary>
    public static void ApplyTitleBar(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            int dark = Current == ThemeChoice.Sombre ? 1 : 0;
            if (DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, 19, ref dark, sizeof(int)); // anciennes versions de Windows 10
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    /// <summary>À appeler par chaque fenêtre : applique la barre de titre dès que la fenêtre existe.</summary>
    public static void Attach(Window window)
    {
        window.SourceInitialized += (_, _) => ApplyTitleBar(window);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
