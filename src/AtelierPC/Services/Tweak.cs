using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AtelierPC.Services;

public record Tweak(string Label, string Key, string Name, int Target, string Group)
{
    private const string Explorer = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer";

    private const string Advanced = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced";

    private const string Content = "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager";

    private const string Style = "Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize";

    private const string Saved = "Software\\AtelierPC\\Reglages24";

    public static readonly Tweak[] All = new Tweak[25]
    {
        new Tweak("Afficher les extensions de fichiers", "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "HideFileExt", 0, "Explorateur"),
        new Tweak("Afficher les fichiers cachés", "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "Hidden", 1, "Explorateur"),
        new Tweak("Ouvrir l’Explorateur sur Ce PC", "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "LaunchTo", 1, "Explorateur"),
        new Tweak("Cases de sélection des fichiers", "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "AutoCheckSelect", 1, "Explorateur"),
        new Tweak("Afficher le chemin complet dans le titre", "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\CabinetState", "FullPath", 1, "Explorateur"),
        new Tweak("Masquer les fichiers récents", "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer", "ShowRecent", 0, "Explorateur"),
        new Tweak("Masquer les dossiers fréquents", "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer", "ShowFrequent", 0, "Explorateur"),
        new Tweak("Masquer les widgets", "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "TaskbarDa", 0, "Barre des tâches"),
        new Tweak("Masquer la vue des tâches", "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "ShowTaskViewButton", 0, "Barre des tâches"),
        new Tweak("Masquer la recherche", "Software\\Microsoft\\Windows\\CurrentVersion\\Search", "SearchboxTaskbarMode", 0, "Barre des tâches"),
        new Tweak("Afficher les secondes dans l’horloge", "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "ShowSecondsInSystemClock", 1, "Barre des tâches"),
        new Tweak("Afficher les détails des transferts", "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\OperationStatusManager", "EnthusiastMode", 1, "Explorateur"),
        new Tweak("Masquer les publicités du fournisseur de synchronisation", "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "ShowSyncProviderNotifications", 0, "Confidentialité"),
        new Tweak("Bloquer les suggestions dans Paramètres", "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "SubscribedContent-338393Enabled", 0, "Confidentialité"),
        new Tweak("Masquer les conseils de prise en main", "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "SubscribedContent-338389Enabled", 0, "Confidentialité"),
        new Tweak("Désactiver les installations suggérées", "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "SilentInstalledAppsEnabled", 0, "Confidentialité"),
        new Tweak("Masquer l’accueil après mise à jour", "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "SubscribedContent-310093Enabled", 0, "Confidentialité"),
        new Tweak("Limiter les suggestions de démarrage", "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "SystemPaneSuggestionsEnabled", 0, "Confidentialité"),
        new Tweak("Masquer les suggestions sur l’écran verrouillé", "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "RotatingLockScreenOverlayEnabled", 0, "Confidentialité"),
        new Tweak("Désactiver les expériences personnalisées", "Software\\Microsoft\\Windows\\CurrentVersion\\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0, "Confidentialité"),
        new Tweak("Désactiver le suivi des lancements", "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "Start_TrackProgs", 0, "Confidentialité"),
        new Tweak("Désactiver la transparence", "Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize", "EnableTransparency", 0, "Performances"),
        new Tweak("Désactiver les captures de jeux en arrière-plan", "Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR", "AppCaptureEnabled", 0, "Performances"),
        new Tweak("Désactiver Game DVR", "System\\GameConfigStore", "GameDVR_Enabled", 0, "Performances"),
        new Tweak("Activer le mode Jeu", "Software\\Microsoft\\GameBar", "AutoGameModeEnabled", 1, "Performances")
    };

    public static readonly Tweak[] Theme = new Tweak[2]
    {
        new Tweak("Applications", "Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize", "AppsUseLightTheme", 0, "Thème"),
        new Tweak("Windows", "Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize", "SystemUsesLightTheme", 0, "Thème")
    };

    public int? Read()
    {
        using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey(Key);
        object obj = registryKey?.GetValue(Name);
        if (obj != null && !(obj is int))
        {
            throw new IOException("Format non pris en charge · " + Label);
        }
        return (int?)obj;
    }

    public string State()
    {
        try
        {
            int? num = Read();
            string result;
            if (num != Target)
            {
                if (num.HasValue)
                {
                    int? num2 = num;
                    result = "Autre valeur · " + num2;
                }
                else
                {
                    result = "Par défaut";
                }
            }
            else
            {
                result = "Appliqué";
            }
            return result;
        }
        catch
        {
            return "Indisponible";
        }
    }

    public void Change(bool undo)
    {
        using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\AtelierPC\\Reglages24");
        int? num = Read();
        string text = registryKey.GetValue(Name) as string;
        if (undo && text == null)
        {
            return;
        }
        if (!undo && text == null)
        {
            registryKey.SetValue(Name, num?.ToString() ?? "absent");
        }
        if (text != null && Group != "Thème" && num != Target && text != (num?.ToString() ?? "absent"))
        {
            throw new IOException("Modification externe · " + Label);
        }
        using RegistryKey registryKey2 = Registry.CurrentUser.CreateSubKey(Key);
        int? num2;
        if (undo)
        {
            num2 = ((text == "absent") ? ((int?)null) : new int?(int.Parse(text)));
        }
        else
        {
            num2 = Target;
        }
        if (!num2.HasValue)
        {
            registryKey2.DeleteValue(Name, throwOnMissingValue: false);
        }
        else
        {
            registryKey2.SetValue(Name, num2.Value, RegistryValueKind.DWord);
        }
        if (Read() != num2)
        {
            throw new IOException("Relecture impossible · " + Label);
        }
        if (undo)
        {
            registryKey.DeleteValue(Name, throwOnMissingValue: false);
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint SendMessageTimeout(nint h, uint msg, nint wp, string lp, uint flags, uint ms, out nint result);

    public static void ApplyTheme(bool dark, bool undo = false)
    {
        Tweak[] theme = Theme;
        for (int i = 0; i < theme.Length; i++)
        {
            (theme[i] with
            {
                Target = ((!dark) ? 1 : 0)
            }).Change(undo);
        }
        SendMessageTimeout(65535, 26u, IntPtr.Zero, "ImmersiveColorSet", 2u, 250u, out var _);
    }
}
