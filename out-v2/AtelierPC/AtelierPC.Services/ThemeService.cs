using System;
using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using AtelierPC.Core.Config;

namespace AtelierPC.Services;

public static class ThemeService
{
	public static ThemeChoice Current { get; private set; }

	public static void Apply(ThemeChoice theme)
	{
		Current = theme;
		Uri source = new Uri((theme == ThemeChoice.Clair) ? "Themes/Light.xaml" : "Themes/Dark.xaml", UriKind.Relative);
		ResourceDictionary resourceDictionary = new ResourceDictionary
		{
			Source = source
		};
		Collection<ResourceDictionary> mergedDictionaries = Application.Current.Resources.MergedDictionaries;
		if (mergedDictionaries.Count > 0)
		{
			mergedDictionaries[0] = resourceDictionary;
		}
		else
		{
			mergedDictionaries.Add(resourceDictionary);
		}
		foreach (Window window in Application.Current.Windows)
		{
			ApplyTitleBar(window);
		}
	}

	public static void ApplyTitleBar(Window window)
	{
		try
		{
			nint handle = new WindowInteropHelper(window).Handle;
			if (handle != IntPtr.Zero)
			{
				int value = ((Current == ThemeChoice.Sombre) ? 1 : 0);
				if (DwmSetWindowAttribute(handle, 20, ref value, 4) != 0)
				{
					DwmSetWindowAttribute(handle, 19, ref value, 4);
				}
			}
		}
		catch (DllNotFoundException)
		{
		}
		catch (EntryPointNotFoundException)
		{
		}
	}

	public static void Attach(Window window)
	{
		window.SourceInitialized += (object? _, EventArgs _) =>
		{
			ApplyTitleBar(window);
		};
	}

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
}
