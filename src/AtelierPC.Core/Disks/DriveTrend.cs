using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using AtelierPC.Core.Config;

namespace AtelierPC.Core.Disks;

public static class DriveTrend
{
    public static string? Key(string pc, SmartReport s)
    {
        string text = s.Serial?.Trim().ToUpperInvariant() ?? "";
        bool flag = string.IsNullOrWhiteSpace(pc) || string.IsNullOrWhiteSpace(s.Model) || text.Length < 4 || text.Distinct().Count() < 2;
        if (!flag)
        {
            bool flag2;
            switch (text)
            {
            case "UNKNOWN":
            case "NONE":
            case "DEFAULT":
            case "123456789":
            case "NOT SPECIFIED":
                flag2 = true;
                break;
            default:
                flag2 = false;
                break;
            }
            flag = flag2;
        }
        if (flag)
        {
            return null;
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{pc}\n{s.Model}\n{text}\n{s.CapacityBytes}")));
    }

    public static (string Text, bool Alert) Compare(DrivePoint a, DrivePoint b)
    {
        List<string> changes = new List<string>();
        if (b.Date <= a.Date || b.Hours < a.Hours || b.Written < a.Written)
        {
            return (Text: "Chronologie ou compteur incohérent · comparaison suspendue.", Alert: true);
        }
        Delta("Erreurs média", a.Media, b.Media);
        Delta("Réallocations", a.Reallocated, b.Reallocated);
        Delta("Secteurs en attente", a.Pending, b.Pending);
        Delta("Secteurs incorrigibles", a.Uncorrectable, b.Uncorrectable);
        Delta("Erreurs de liaison", a.Link, b.Link);
        Delta("Arrêts brutaux", a.Unsafe, b.Unsafe);
        if (b.State > a.State && a.State != DiskHealth.Inconnu)
        {
            changes.Add("État dégradé");
        }
        if (b.State == DiskHealth.Inconnu)
        {
            changes.Add("État inconnu");
        }
        bool item = changes.Count > 0;
        if (b.Life < a.Life)
        {
            changes.Add($"Endurance −{a.Life - b.Life} pt");
        }
        int? num = b.Celsius - a.Celsius;
        if (num.HasValue)
        {
            int valueOrDefault = num.GetValueOrDefault();
            changes.Add($"Température {valueOrDefault:+0;-0;0} °C");
        }
        double? num2 = b.Written - a.Written;
        if (num2.HasValue)
        {
            double valueOrDefault2 = num2.GetValueOrDefault();
            changes.Add($"Écrit +{valueOrDefault2 * 1000.0:N2} Go");
        }
        return (Text: $"Depuis le {a.Date:dd/MM HH:mm} · " + ((changes.Count == 0) ? "Aucune variation mesurable" : string.Join(" · ", changes)), Alert: item);
        void Delta(string label, long? x, long? y)
        {
            if (y > x)
            {
                changes.Add($"{label} +{y - x}");
            }
        }
    }

    public static void Record(List<DiskHealthEntry> entries, string root, string pc, DateTimeOffset now)
    {
        string?[] array = entries.Select((DiskHealthEntry e) => Key(pc, e.Smart)).ToArray();
        for (int num = 0; num < entries.Count; num++)
        {
            DiskHealthEntry diskHealthEntry = entries[num];
            string? key = array[num];
            if (key == null || array.Count((string? x) => x == key) != 1)
            {
                entries[num] = diskHealthEntry with
                {
                    Trend = "Historique désactivé · identification absente ou ambiguë."
                };
                continue;
            }
            try
            {
                string path = Path.Combine(root, "SuiviSMART", key + ".json");
                JsonStore.LoadResult<List<DrivePoint>> loadResult = JsonStore.Load(path, () => new List<DrivePoint>());
                if (loadResult.Error != null || loadResult.Value.Any((DrivePoint p) => p == null))
                {
                    throw new InvalidDataException("Historique illisible.");
                }
                List<DrivePoint> list = loadResult.Value.TakeLast(719).ToList();
                DrivePoint drivePoint = DrivePoint.From(diskHealthEntry, now);
                string trend;
                bool alert;
                if (list.Count != 0)
                {
                    (trend, alert) = Compare(list[list.Count - 1], drivePoint);
                }
                else
                {
                    trend = "Premier relevé · comparaison au prochain contrôle.";
                    alert = false;
                }
                list.Add(drivePoint);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                JsonStore.Save(path, list);
                entries[num] = diskHealthEntry with
                {
                    Trend = trend,
                    Alert = alert,
                    History = list
                };
            }
            catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException) ? true : false)
            {
                entries[num] = diskHealthEntry with
                {
                    Trend = "Historique indisponible · " + ex.Message
                };
            }
        }
    }
}
