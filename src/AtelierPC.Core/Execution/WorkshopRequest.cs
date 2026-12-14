using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace AtelierPC.Core.Execution;

public record WorkshopRequest(string Operation, string Program = "", string Medium = "Any", string InterfaceId = "", string Family = "IPv4", string Servers = "", int Days = 0)
{
    public string Summary
    {
        get
        {
            switch (Operation)
            {
            case "Block":
            case "Allow":
            {
                string program = Program;
                string medium = Medium;
                string text;
                if (medium == "Any")
                {
                    text = "Toutes les connexions";
                }
                else
                {
                    text = ((!(medium == "Wired")) ? "Wi-Fi" : "Ethernet");
                }
                return program + " · " + text;
            }
            case "Dns":
            case "Auto":
            case "Restore":
                return InterfaceId + " · " + Family + " " + Servers;
            case "Pause":
                return Days + " jours";
            default:
                return "";
            }
        }
    }

    public string[] Arguments()
    {
        List<string> list = new List<string> { "-Operation", Operation };
        switch (Operation)
        {
        case "Allow":
        case "Block":
        {
            bool flag;
            switch (Medium)
            {
            case "Wireless":
            case "Wired":
            case "Any":
                flag = true;
                break;
            default:
                flag = false;
                break;
            }
            if (flag && Program.Length >= 7 && char.IsAsciiLetter(Program[0]) && Program.StartsWith(Program[0] + ":\\") && Program.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                string program = Program;
                if (program.Substring(2, program.Length - 2).IndexOfAny(new char[8] { '*', '?', '%', '"', ':', '\n', '\r', '|' }) < 0)
                {
                    list.AddRange(new string[4] { "-Program", Program, "-Medium", Medium });
                    break;
                }
            }
            throw new ArgumentException("Choisissez un fichier .exe local.");
        }
        case "Restore":
        case "Dns":
        case "Auto":
        {
            bool flag = !Guid.TryParse(InterfaceId, out var result);
            if (!flag)
            {
                string family = Family;
                bool flag2 = ((family == "IPv4" || family == "IPv6") ? true : false);
                flag = !flag2;
            }
            if (flag)
            {
                throw new ArgumentException("Sélectionnez une carte et une famille IP.");
            }
            list.AddRange(new string[4]
            {
                "-InterfaceId",
                result.ToString("B"),
                "-Family",
                Family
            });
            if (!(Operation == "Dns"))
            {
                break;
            }
            string[] array = Servers.Split(new char[3] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int num = array.Length;
            if ((num < 1 || num > 2) ? true : false)
            {
                throw new ArgumentException("Indiquez un ou deux serveurs DNS.");
            }
            HashSet<string> hashSet = new HashSet<string>();
            string[] array2 = array;
            foreach (string text in array2)
            {
                if (!IPAddress.TryParse(text, out IPAddress? address) || address.AddressFamily != (AddressFamily)((Family == "IPv4") ? 2 : 23) || (Family == "IPv4" && address.ToString() != text) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) || address.IsIPv6Multicast || (Family == "IPv4" && address.GetAddressBytes()[0] >= 224) || !hashSet.Add(address.ToString()))
                {
                    throw new ArgumentException("Adresses DNS invalides, incompatibles ou identiques.");
                }
            }
            list.AddRange(new string[2]
            {
                "-Servers",
                string.Join(",", array)
            });
            break;
        }
        case "Pause":
        {
            bool flag;
            switch (Days)
            {
            case 7:
            case 14:
            case 21:
            case 28:
            case 35:
                flag = true;
                break;
            default:
                flag = false;
                break;
            }
            if (!flag)
            {
                throw new ArgumentException("Durée non autorisée.");
            }
            list.AddRange(new string[2]
            {
                "-Days",
                Days.ToString()
            });
            break;
        }
        default:
            throw new ArgumentException("Commande inconnue.");
        case "Privacy":
        case "Resume":
        case "UndoPrivacy":
            break;
        }
        return list.ToArray();
    }
}
