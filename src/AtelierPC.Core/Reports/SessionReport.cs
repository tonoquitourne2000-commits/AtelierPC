using System;
using System.Linq;
using System.Net;
using System.Text.Json;

namespace AtelierPC.Core.Reports;

/// <summary>Synthèse d'intervention (extrait du journal de session), exportable et archivée dans Rapports\Historique.</summary>
public record SessionReport(DateTime Date, string Client, string Folder, string Technician, string Machine, string? Manufacturer, string? Model, string? Serial, string? Windows, string Notes, bool Technical, bool Simulation, SessionLine[] Lines)
{
    /// <summary>Nom de l'atelier (paramètres) ; vide dans les anciennes archives.</summary>
    public string Company { get; init; } = string.Empty;
    /// <summary>Activité et coordonnées de l'atelier (paramètres).</summary>
    public string BrandLines { get; init; } = string.Empty;

    private static string Csv(string s)
    {
        return "\"" + ("'=+-@".Contains(s.TrimStart().FirstOrDefault()) ? "'" : "") + s.Replace("\"", "\"\"") + "\"";
    }

    private static string H(string s)
    {
        return WebUtility.HtmlEncode(s);
    }

    private static string Value(string? s)
    {
        if (!string.IsNullOrWhiteSpace(s))
        {
            return s;
        }
        return "Non disponible";
    }

    private static string Color(string kind)
    {
        return kind switch
        {
            "ok" => "#137649", 
            "warn" => "#a55400", 
            "error" => "#ba2334", 
            _ => "#536477", 
        };
    }

    public string Render(string extension)
    {
        string title = (Simulation ? "SIMULATION · " : "") + (Technical ? "Journal technique" : "Synthèse client");
        string text = $"{Date:dd/MM/yyyy HH:mm} · Dossier {Value(Folder)} · {Value(Client)}\nTechnicien · {Value(Technician)}\n{Machine} · {Value(Manufacturer)} · {Value(Model)}\nSérie · {Value(Serial)} · {Value(Windows)}";
        string text2 = ((Lines.Length == 0) ? "Aucune opération à afficher." : "Extrait du journal en direct. Les couleurs indiquent le résultat des opérations, sans certifier l’état du matériel.");
        switch (extension)
        {
        case ".json":
            return JsonSerializer.Serialize(this, new JsonSerializerOptions
            {
                WriteIndented = true
            });
        case ".csv":
            return "Poste;Série;Export;Mode;Heure;Type;Message\r\n" + string.Join("\r\n", Lines.Select((SessionLine l) => string.Join(";", new string[7]
            {
                Machine,
                Value(Serial),
                Date.ToString("s"),
                title,
                l.Time,
                l.Kind,
                l.Text
            }.Select(Csv))));
        case ".txt":
        {
            string?[] parts = { Company, BrandLines, title, text, text2, string.Join("\n", Lines.Select((SessionLine l) => l.Time + " " + l.Text)), Notes };
            return string.Join("\n", parts);
        }
        case ".html":
            return $"<!doctype html><html lang=\"fr\"><meta charset=\"utf-8\"><title>{H(title)} · {H(Machine)}</title>\n<style>\nbody{{font:15px/1.5 system-ui;color:#162f48;margin:4% auto;max-width:840px;padding:0 20px;overflow-wrap:anywhere}}\nh1{{margin:0;color:#03568c}}header{{border-bottom:3px solid #009cba;padding-bottom:15px}}\np,td{{white-space:pre-wrap}}table{{width:100%;border-collapse:collapse;table-layout:fixed}}\ntd,th{{text-align:left;vertical-align:top;padding:8px;border-bottom:1px solid #c9d6df}}\ntr{{break-inside:avoid}}button{{float:right;padding:10px}}th:first-child{{width:85px}}\n@page{{size:A4;margin:16mm}}\n@media print{{button{{display:none}}body{{margin:0;padding:0;font-size:10pt}} }}\n</style><header><button onclick=\"window.print()\">Imprimer / PDF</button>\n<h1>{H(Company)}</h1><p>{H(BrandLines)}</p></header><h2>{H(title)}</h2><p>{H(text)}</p>\n<p>{H(text2)}</p><table><thead><tr><th>Heure</th><th>Opération</th></tr></thead><tbody>\n{string.Concat(Lines.Select((SessionLine l) => $"<tr><td>{H(l.Time)}</td><td style='color:{Color(l.Kind)}'>{H(l.Text)}</td></tr>"))}\n</tbody></table><h2>Observations et recommandations</h2><p>{H(Notes)}</p></html>";
        default:
            throw new ArgumentException("Extension non prise en charge.");
        }
    }
}
