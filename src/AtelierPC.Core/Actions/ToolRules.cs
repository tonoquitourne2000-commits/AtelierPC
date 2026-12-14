using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace AtelierPC.Core.Actions;

public static class ToolRules
{
    private const string Begin = "# AtelierPC 2.4 BEGIN";

    private const string End = "# AtelierPC 2.4 END";

    public static string[] OptionalApps = new string[26]
    {
        "Clipchamp.Clipchamp", "Microsoft.BingNews", "Microsoft.BingWeather", "Microsoft.GetHelp", "Microsoft.Getstarted", "Microsoft.MicrosoftOfficeHub", "Microsoft.MicrosoftSolitaireCollection", "Microsoft.People", "Microsoft.SkypeApp", "Microsoft.WindowsFeedbackHub",
        "Microsoft.WindowsMaps", "Microsoft.YourPhone", "Microsoft.ZuneMusic", "Microsoft.ZuneVideo", "Microsoft.Todos", "Microsoft.PowerAutomateDesktop", "Microsoft.GamingApp", "Microsoft.XboxGamingOverlay", "MSTeams", "Microsoft.OutlookForWindows",
        "Microsoft.Copilot", "Microsoft.MicrosoftStickyNotes", "Microsoft.Microsoft3DViewer", "Microsoft.MixedReality.Portal", "Microsoft.BingSearch", "Microsoft.WindowsSoundRecorder"
    };

    public static bool Dark(TimeSpan now, TimeSpan light, TimeSpan dark)
    {
        if (light == dark)
        {
            throw new ArgumentException("Les horaires doivent être différents.");
        }
        if (!(light < dark))
        {
            if (now >= dark)
            {
                return now < light;
            }
            return false;
        }
        if (!(now < light))
        {
            return now >= dark;
        }
        return true;
    }

    public static string[] Domains(string input)
    {
        string[] array = input.ToLowerInvariant().Split(new char[5] { '\n', '\r', ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).Distinct()
            .ToArray();
        int num = array.Length;
        if ((num < 1 || num > 1000) ? true : false)
        {
            throw new ArgumentException("Indiquez de 1 à 1 000 noms de domaine.");
        }
        string[] array2 = array;
        foreach (string text in array2)
        {
            if (text.Length > 253 || !text.Contains('.') || IPAddress.TryParse(text, out _) || text.Split('.').Any((string part) => !Regex.IsMatch(part, "^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\\z")))
            {
                throw new ArgumentException("Nom de domaine non valide · " + text);
            }
        }
        return array;
    }

    public static (string Before, string[] Domains) ReadBlock(string original)
    {
        int num = original.IndexOf("\r\n# AtelierPC 2.4 BEGIN\r\n", StringComparison.Ordinal);
        if (!original.Contains("# AtelierPC 2.4 BEGIN") && !original.Contains("# AtelierPC 2.4 END"))
        {
            return (Before: original, Domains: Array.Empty<string>());
        }
        if (num < 0 || original.IndexOf("# AtelierPC 2.4 BEGIN", StringComparison.Ordinal) != num + 2 || original.LastIndexOf("# AtelierPC 2.4 BEGIN", StringComparison.Ordinal) != num + 2 || !original.EndsWith("# AtelierPC 2.4 END\r\n", StringComparison.Ordinal))
        {
            throw new InvalidDataException("Le fichier hosts a été modifié. Vérifiez le bloc AtelierPC manuellement.");
        }
        string text = original;
        int num2 = num + "# AtelierPC 2.4 BEGIN".Length + 4;
        int num3 = "# AtelierPC 2.4 END".Length + 2;
        string[] array = text.Substring(num2, text.Length - num3 - num2).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        if (array.Length == 0 || array.Any((string x) => !x.StartsWith("0.0.0.0 ")))
        {
            throw new InvalidDataException("Bloc modifié.");
        }
        string[] array2 = Domains(string.Join("\n", array.Select((string x) => x.Substring(8, x.Length - 8))));
        string text2 = Block(array2);
        text = original;
        num3 = num;
        if (text2 != text.Substring(num3, text.Length - num3))
        {
            throw new InvalidDataException("Bloc modifié.");
        }
        return (Before: original.Substring(0, num), Domains: array2);
    }

    private static string Block(string[] domains)
    {
        return string.Concat("\r\n# AtelierPC 2.4 BEGIN\r\n", string.Concat(domains.Select((string x) => "0.0.0.0 " + x + "\r\n")), "# AtelierPC 2.4 END\r\n");
    }

    public static string Rewrite(string original, string? domains)
    {
        return ReadBlock(original).Before + ((domains == null) ? "" : Block(Domains(domains)));
    }

    public static bool Eligible(string path, DateTime cutoff)
    {
        FileInfo fileInfo = new FileInfo(path);
        if (fileInfo.Exists && fileInfo.LastWriteTimeUtc < cutoff)
        {
            return (fileInfo.Attributes & (FileAttributes.ReadOnly | FileAttributes.System | FileAttributes.ReparsePoint)) == 0;
        }
        return false;
    }
}
