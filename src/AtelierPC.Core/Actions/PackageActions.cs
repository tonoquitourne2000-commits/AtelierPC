using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AtelierPC.Core.Config;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;

namespace AtelierPC.Core.Actions;

public static class PackageActions
{
    public const string Update = "catalogue-update";

    public const string Remove = "catalogue-remove";

    public static ActionDefinition Create(bool remove)
    {
        return new ActionDefinition
        {
            Id = (remove ? "catalogue-remove" : "catalogue-update"),
            Title = (remove ? "Désinstaller un logiciel" : "Mettre à jour un logiciel"),
            Description = "Traiter le paquet exact de la source WinGet.",
            Page = AppPage.Preparation,
            HiddenFromCards = true,
            Risk = RiskLevel.ModifieLeSysteme,
            Cancellable = true,
            NeedsInternet = true,
            Run = (ActionContext ctx) => Run(ctx, remove)
        };
    }

    public static async Task<ActionResult> Run(ActionContext ctx, bool remove)
    {
        var software = ctx.Inputs.Software;
        if (software != null && software.Count == 1)
        {
            SoftwareItem item = software[0];
            if (AppSettings.IsValidWingetId(item.WingetId) && char.IsAsciiLetterOrDigit(item.WingetId[0]))
            {
                string? text = ctx.Tools.FindWinget();
                if (text == null)
                {
                    return ActionResult.Failed("WinGet absent.");
                }
                List<string> list = new List<string>
                {
                    remove ? "uninstall" : "upgrade",
                    "--id",
                    item.WingetId,
                    "--exact",
                    "--source",
                    "winget",
                    "--silent",
                    "--disable-interactivity",
                    "--accept-source-agreements"
                };
                if (!remove)
                {
                    list.Add("--accept-package-agreements");
                }
                ProcessOutcome processOutcome = await ctx.Exec(new ProcessSpec(text, list)
                {
                    Encoding = OutputEncoding.Utf8,
                    Timeout = TimeSpan.FromMinutes(30L)
                });
                if (processOutcome.Simulated)
                {
                    return ActionResult.Warning("Simulation · " + item.Name);
                }
                if (processOutcome.TimedOut)
                {
                    return ActionResult.Failed("Délai dépassé · " + item.Name);
                }
                if (!remove)
                {
                    return ExitCodes.WingetPackage(processOutcome.ExitCode, item.Name);
                }
                ActionResult result;
                switch (processOutcome.ExitCode)
                {
                case 0:
                    result = ActionResult.Ok(item.Name + " · désinstallation terminée.");
                    break;
                case -1978334967:
                case 3010:
                    result = ActionResult.Ok(item.Name + " · redémarrage nécessaire.", reboot: true);
                    break;
                default:
                    result = ActionResult.Failed($"{item.Name} · désinstallation non confirmée (0x{processOutcome.ExitCode:X8}).");
                    break;
                }
                return result;
            }
        }
        return ActionResult.Failed("Paquet invalide.");
    }
}
