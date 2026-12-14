using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;
using Microsoft.Win32;

namespace AtelierPC.Core.Actions;

public static class PrivacyActions
{
    private const string Policy = "SOFTWARE\\Policies\\Microsoft\\Windows\\DataCollection";

    private const string Backup = "SOFTWARE\\AtelierPC\\Confidentialite";

    private const string Value = "AllowTelemetry";

    public static IEnumerable<ActionDefinition> Create()
    {
        yield return Removal("OneDrive", "Microsoft.OneDrive", "Désinstalle le client de synchronisation. AtelierPC ne supprime aucun dossier OneDrive.", "Vérifiez la fin de la synchronisation et conservez une copie locale des fichiers nécessaires. Les fichiers uniquement en ligne resteront accessibles sur le Web.");
        yield return Removal("Edge", "Microsoft.Edge", "Désinstalle le navigateur si Windows le permet. WebView2 reste installé. Si Windows refuse, utilisez la carte Microsoft Edge discret.", "Installez un autre navigateur, définissez-le par défaut, sauvegardez vos favoris et fermez Edge. Certaines éditions ou régions interdisent sa désinstallation.");
        yield return new ActionDefinition
        {
            Id = "diagnostic-windows-minimum",
            Title = "Télémétrie Windows",
            Page = AppPage.Personnalisation,
            Risk = RiskLevel.ModifieLeSysteme,
            Description = "Désactive les données de diagnostic facultatives pour ce PC. Sur les éditions Entreprise et Éducation compatibles, demande aussi l’arrêt des données obligatoires.",
            Note = "Famille et Pro conservent les données obligatoires. Une stratégie d’entreprise peut prévaloir. Redémarrage conseillé.",
            RunLabel = "Désactiver la télémétrie facultative",
            UndoLabel = "Restaurer le réglage initial",
            Confirmation = "Limiter les diagnostics Windows pour tous les utilisateurs ? Le réglage actuel sera sauvegardé sur ce PC.",
            UndoConfirmation = "Rétablir le niveau de diagnostic sauvegardé sur ce PC ?",
            ReadState = (ActionContext _) => Task.FromResult<string?>(OperatingSystem.IsWindows() ? State() : "Non disponible"),
            Run = (ActionContext c) => Change(c, restore: false),
            Undo = (ActionContext c) => Change(c, restore: true)
        };
    }

    private static ActionDefinition Removal(string name, string id, string description, string notice)
    {
        return new ActionDefinition
        {
            Id = "desinstaller-" + name.ToLowerInvariant(),
            Title = "Microsoft " + name,
            Page = AppPage.Personnalisation,
            Risk = RiskLevel.Sensible,
            RunLabel = "Désinstaller " + name,
            Description = description,
            Confirmation = notice + "\n\nDésinstaller Microsoft " + name + " sur ce poste ?",
            Note = "Désinstallation Windows via WinGet. Réinstallation séparée.",
            ReadState = async (ActionContext c) =>
            {
                bool? flag = await Installed(c, id);
                return (!flag.HasValue) ? "Non disponible" : ((flag != true) ? "Non détecté par WinGet" : "Installé");
            },
            Run = (ActionContext c) => Uninstall(c, name, id)
        };
    }

    private static async Task<bool?> Installed(ActionContext ctx, string id)
    {
        string? text = ctx.Tools.FindWinget();
        if (text == null)
        {
            return null;
        }
        ProcessOutcome processOutcome = await ctx.Exec(new ProcessSpec(text, new string[7] { "list", "--id", id, "--exact", "--source", "winget", "--disable-interactivity" })
        {
            ReadOnly = true,
            QuietOutput = true,
            Encoding = OutputEncoding.Utf8,
            Timeout = TimeSpan.FromSeconds(30L)
        });
        if (processOutcome.TimedOut)
        {
            return null;
        }
        return processOutcome.ExitCode switch
        {
            0 => (bool?)true, 
            -1978335212 => false, 
            _ => null, 
        };
    }

    private static async Task<ActionResult> Uninstall(ActionContext ctx, string name, string id)
    {
        if (ctx.Simulation)
        {
            ctx.MarkSimulated();
            ctx.Info("[SIMULATION] Désinstallation de " + name);
            return ActionResult.Ok("Aucune désinstallation exécutée.");
        }
        string? text = ctx.Tools.FindWinget();
        if (text != null)
        {
            ctx.Step("Désinstallation de " + name + " · répondez aux éventuelles fenêtres Windows");
            ProcessOutcome processOutcome = await ctx.Exec(new ProcessSpec(text, new string[7] { "uninstall", "--id", id, "--exact", "--source", "winget", "--disable-interactivity" })
            {
                Encoding = OutputEncoding.Utf8,
                Timeout = TimeSpan.FromMinutes(10L)
            });
            ctx.Info($"{name} · WinGet 0x{processOutcome.ExitCode:X8}");
            if (processOutcome.TimedOut)
            {
                return ActionResult.Warning("Délai dépassé. Vérifiez les applications installées avant toute nouvelle tentative.");
            }
            int exitCode = processOutcome.ExitCode;
            if ((exitCode == -1978334967 || exitCode == 3010) ? true : false)
            {
                return ActionResult.Warning(name + " · redémarrage nécessaire.", reboot: true);
            }
            if (processOutcome.ExitCode == 0)
            {
                if (await Installed(ctx, id) == false)
                {
                    return ActionResult.Ok(name + " désinstallé, absence confirmée par WinGet.");
                }
                return ActionResult.Warning("Désinstallation de " + name + " non confirmée. Vérifiez les applications installées.");
            }
        }
        await ctx.OpenInShell("ms-settings:appsfeatures");
        return ActionResult.Warning($"Désinstallation de {name} non confirmée. Dans Applications installées, recherchez Microsoft {name}. Si Windows ne propose pas Désinstaller, aucune suppression forcée ne sera effectuée.");
    }

    public static int Minimum(string? edition)
    {
        switch (edition)
        {
        case "EducationN":
        case "Enterprise":
        case "EnterpriseN":
        case "EnterpriseS":
        case "EnterpriseSN":
        case "Education":
        case "IoTEnterprise":
        case "IoTEnterpriseS":
            return 0;
        default:
            return 1;
        }
    }

    [SupportedOSPlatform("windows")]
    private static int Target()
    {
        using RegistryKey? registryKey = Registry.LocalMachine.OpenSubKey("SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion");
        return Minimum(registryKey?.GetValue("EditionID") as string);
    }

    /// <summary>Valeur DWORD (0 à 4) d'une stratégie ; -1 si absente. Refuse toute valeur inattendue.</summary>
    [SupportedOSPlatform("windows")]
    private static int Read(string path, string key)
    {
        using RegistryKey? k = Registry.LocalMachine.OpenSubKey(path);
        object? value = k?.GetValue(key);
        if (k is null || value is null) return -1;
        if (k.GetValueKind(key) != RegistryValueKind.DWord || value is not int n || n < 0 || n > 4)
            throw new InvalidDataException("Valeur de stratégie non reconnue. Modification refusée.");
        return n;
    }

    [SupportedOSPlatform("windows")]
    private static string State()
    {
        switch (Read("SOFTWARE\\Policies\\Microsoft\\Windows\\DataCollection", "AllowTelemetry"))
        {
        case -1:
            return "Stratégie non définie · réglage Windows";
        case 0:
            if (Target() == 0)
            {
                return "Arrêt des diagnostics demandé par stratégie";
            }
            goto case 1;
        case 1:
            return "Données obligatoires uniquement selon l’édition";
        default:
            return "Niveau de diagnostic supérieur au minimum";
        }
    }

    private static Task<ActionResult> Change(ActionContext c, bool restore)
    {
        if (c.Simulation)
        {
            c.MarkSimulated();
            c.Info("[SIMULATION] Télémétrie Windows");
            return Task.FromResult(ActionResult.Ok("Stratégie inchangée."));
        }
        if (!OperatingSystem.IsWindows())
        {
            return Task.FromResult(ActionResult.Failed("Windows requis."));
        }
        return Task.FromResult(Apply(restore));
    }

    [SupportedOSPlatform("windows")]
    private static ActionResult Apply(bool restore)
    {
        int num = Read("SOFTWARE\\Policies\\Microsoft\\Windows\\DataCollection", "AllowTelemetry");
        int num2 = Read("SOFTWARE\\AtelierPC\\Confidentialite", "Initial");
        int num3 = Read("SOFTWARE\\AtelierPC\\Confidentialite", "Applique");
        if ((num2 < 0) & restore)
        {
            return ActionResult.Warning("Aucun réglage initial sauvegardé.");
        }
        if (num2 >= 0 && num != num3 && (!restore || num != ((num2 == 4) ? (-1) : num2)))
        {
            return ActionResult.Warning("La stratégie a changé en dehors d’AtelierPC. Aucune modification.");
        }
        if (num == 4)
        {
            return ActionResult.Warning("Niveau non pris en charge.");
        }
        int num4;
        if (restore)
        {
            num4 = ((num2 == 4) ? (-1) : num2);
        }
        else
        {
            num4 = ((num != 0) ? Target() : 0);
        }
        if (!restore && num == num4)
        {
            return ActionResult.Ok("Stratégie déjà au minimum.");
        }
        using RegistryKey? registryKey = Registry.LocalMachine.CreateSubKey("SOFTWARE\\AtelierPC\\Confidentialite");
        if (!restore)
        {
            if (num2 < 0)
            {
                registryKey.SetValue("Initial", (num < 0) ? 4 : num, RegistryValueKind.DWord);
            }
            registryKey.SetValue("Applique", num4, RegistryValueKind.DWord);
            registryKey.Flush();
        }
        using RegistryKey registryKey2 = Registry.LocalMachine.CreateSubKey("SOFTWARE\\Policies\\Microsoft\\Windows\\DataCollection");
        if (num4 < 0)
        {
            registryKey2.DeleteValue("AllowTelemetry", throwOnMissingValue: false);
        }
        else
        {
            registryKey2.SetValue("AllowTelemetry", num4, RegistryValueKind.DWord);
        }
        if (Read("SOFTWARE\\Policies\\Microsoft\\Windows\\DataCollection", "AllowTelemetry") != num4)
        {
            return ActionResult.Failed("Le réglage n’a pas pu être vérifié.");
        }
        if (restore)
        {
            registryKey.DeleteValue("Initial", throwOnMissingValue: false);
            registryKey.DeleteValue("Applique", throwOnMissingValue: false);
        }
        return ActionResult.Ok((restore ? "Réglage initial restauré. " : "Stratégie enregistrée. ") + State() + ". Redémarrage conseillé.");
    }
}
