using System.Text;

namespace AtelierPC.Core.Reports;

/// <summary>Niveau d'un point de contrôle, du meilleur au pire.</summary>
public enum CheckStatus
{
    Ok,
    Info,
    Attention,
    Probleme,
}

/// <summary>Point de contrôle d'un diagnostic.</summary>
public sealed record CheckItem(string Category, string Title, CheckStatus Status, string Detail, string? Advice = null)
{
    public string StatusLabel => HtmlReport.Label(Status);
}

/// <summary>
/// Rapport HTML autonome (une seule page, styles intégrés, lisible et imprimable hors ligne).
/// Toutes les valeurs sont échappées.
/// </summary>
public sealed class HtmlReport
{
    private readonly StringBuilder _body = new();
    private readonly string _title;

    public HtmlReport(string title, string subtitle, string brand, string? brandLines = null)
    {
        _title = title;
        _body.Append("<header><div class=\"brand\">").Append(E(brand)).Append("</div>");
        if (!string.IsNullOrWhiteSpace(brandLines)) _body.Append("<div class=\"contact\">").Append(E(brandLines)).Append("</div>");
        _body.Append("<h1>").Append(E(title)).Append("</h1><p class=\"sub\">").Append(E(subtitle)).Append("</p></header>");
    }

    /// <summary>Bandeau de conclusion générale (couleur selon l'état).</summary>
    public HtmlReport Verdict(CheckStatus status, string text)
    {
        _body.Append("<section class=\"verdict ").Append(Css(status)).Append("\"><span class=\"pill\">").Append(E(Label(status)))
             .Append("</span><b>").Append(E(text)).Append("</b></section>");
        return this;
    }

    /// <summary>Cartes de synthèse (une par composant).</summary>
    public HtmlReport Summary(IEnumerable<(string Title, string Text, CheckStatus Status)> items)
    {
        _body.Append("<div class=\"cards\">");
        foreach (var (title, text, status) in items)
            _body.Append("<div class=\"card ").Append(Css(status)).Append("\"><div class=\"ct\">").Append(E(title)).Append("</div><span class=\"pill\">")
                 .Append(E(Label(status))).Append("</span><div class=\"cv\">").Append(E(text)).Append("</div></div>");
        _body.Append("</div>");
        return this;
    }

    /// <summary>Échappe les caractères spéciaux du HTML. Les accents restent lisibles (page en UTF-8).</summary>
    public static string E(string? s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        var sb = new StringBuilder(s.Length + 16);
        foreach (var c in s)
        {
            switch (c)
            {
                case '&': sb.Append("&amp;"); break;
                case '<': sb.Append("&lt;"); break;
                case '>': sb.Append("&gt;"); break;
                case '"': sb.Append("&quot;"); break;
                case '\'': sb.Append("&#39;"); break;
                default:
                    if (!char.IsControl(c) || c is '\n' or '\t') sb.Append(c);
                    break;
            }
        }
        return sb.ToString();
    }

    public static string Label(CheckStatus s) => s switch
    {
        CheckStatus.Ok => "OK",
        CheckStatus.Info => "Info",
        CheckStatus.Attention => "Attention",
        _ => "Problème",
    };

    private static string Css(CheckStatus s) => s switch
    {
        CheckStatus.Ok => "ok",
        CheckStatus.Info => "info",
        CheckStatus.Attention => "warn",
        _ => "bad",
    };

    public HtmlReport Score(int score, string grade, string comment)
    {
        var css = score >= 85 ? "ok" : score >= 70 ? "info" : score >= 50 ? "warn" : "bad";
        _body.Append("<section class=\"score ").Append(css).Append("\"><div class=\"big\">").Append(score).Append("<span>/100</span></div><div><div class=\"grade\">")
             .Append(E(grade)).Append("</div><p>").Append(E(comment)).Append("</p></div></section>");
        return this;
    }

    public HtmlReport Section(string title)
    {
        _body.Append("<h2>").Append(E(title)).Append("</h2>");
        return this;
    }

    public HtmlReport Paragraph(string text)
    {
        _body.Append("<p>").Append(E(text)).Append("</p>");
        return this;
    }

    public HtmlReport KeyValues(IEnumerable<(string Key, string? Value)> pairs)
    {
        _body.Append("<table class=\"kv\">");
        foreach (var (k, v) in pairs)
            if (!string.IsNullOrWhiteSpace(v))
                _body.Append("<tr><th>").Append(E(k)).Append("</th><td>").Append(E(v)).Append("</td></tr>");
        _body.Append("</table>");
        return this;
    }

    /// <summary>Tableau ; la colonne d'état facultative colore la ligne.</summary>
    public HtmlReport Table(IReadOnlyList<string> headers, IEnumerable<(IReadOnlyList<string> Cells, CheckStatus? Status)> rows)
    {
        _body.Append("<table class=\"grid\"><tr>");
        foreach (var h in headers) _body.Append("<th>").Append(E(h)).Append("</th>");
        _body.Append("</tr>");
        foreach (var (cells, status) in rows)
        {
            _body.Append(status is { } s ? $"<tr class=\"{Css(s)}\">" : "<tr>");
            for (int i = 0; i < cells.Count; i++)
            {
                // Dernière colonne « État » : affichée comme une pastille colorée.
                if (status is not null && i == cells.Count - 1 && headers.Count > 0 && headers[^1] == "État")
                    _body.Append("<td><span class=\"pill\">").Append(E(cells[i])).Append("</span></td>");
                else
                    _body.Append("<td>").Append(E(cells[i])).Append("</td>");
            }
            _body.Append("</tr>");
        }
        _body.Append("</table>");
        return this;
    }

    /// <summary>Carte de la surface d'un disque : 256 zones colorées selon le pire résultat observé.</summary>
    public HtmlReport SurfaceMap(IReadOnlyList<byte> zones)
    {
        string[] colors = { "#b6c1cb", "#16875a", "#f0ac36", "#e36c19", "#bc2847" };
        _body.Append("<h2>Carte de la surface</h2><p>Pire résultat observé par zone : gris = non lue, vert = moins de 200 ms, jaune = 200 à 999 ms, orange = 1 seconde ou plus, rouge = erreur de lecture. Une zone peut n'être lue que partiellement (analyse rapide).</p>")
             .Append("<div style=\"display:grid;grid-template-columns:repeat(32,1fr);gap:2px;print-color-adjust:exact;-webkit-print-color-adjust:exact\">");
        for (int i = 0; i < zones.Count; i++)
            _body.Append("<span title=\"Zone ").Append(i + 1).Append("\" style=\"height:13px;background:").Append(colors[Math.Min(zones[i], (byte)4)]).Append("\"></span>");
        _body.Append("</div>");
        return this;
    }

    public HtmlReport Checks(IEnumerable<CheckItem> checks)
    {
        _body.Append("<div class=\"checks\">");
        foreach (var c in checks)
        {
            _body.Append("<div class=\"check ").Append(Css(c.Status)).Append("\"><span class=\"pill\">").Append(E(Label(c.Status))).Append("</span><div><b>")
                 .Append(E(c.Title)).Append("</b><div>").Append(E(c.Detail)).Append("</div>");
            if (!string.IsNullOrWhiteSpace(c.Advice)) _body.Append("<div class=\"advice\">").Append(E(c.Advice)).Append("</div>");
            _body.Append("</div></div>");
        }
        _body.Append("</div>");
        return this;
    }

    public string Build(DateTime generated)
    {
        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html lang=\"fr\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>")
          .Append(E(_title)).Append("</title><style>").Append(Style).Append("</style></head><body><main>")
          .Append(_body)
          .Append("<footer>Rapport généré par AtelierPC le ").Append(E(generated.ToString("dd'/'MM'/'yyyy 'à' HH:mm", System.Globalization.CultureInfo.InvariantCulture))).Append(". Analyse en lecture seule.</footer>")
          .Append("</main></body></html>");
        return sb.ToString();
    }

    public string Save(string path, DateTime generated)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Build(generated), new UTF8Encoding(false));
        return path;
    }

    private const string Style = """
        :root{--navy:#011535;--blue:#0058A8;--ok:#14663F;--okb:#E3F5EC;--info:#0B4A8C;--infob:#E3EEFC;--warn:#8A4500;--warnb:#FFF1E3;--bad:#A3161F;--badb:#FDE7E9;--line:#D9E2EF;--muted:#4A5D78}
        *{box-sizing:border-box}body{margin:0;background:#F3F6FB;color:#0B1B33;font:15px/1.5 "Segoe UI",system-ui,sans-serif}
        main{max-width:1000px;margin:0 auto;padding:28px 24px 40px}
        header{background:var(--navy);color:#FAFAFC;border-radius:14px;padding:22px 26px;margin-bottom:22px}
        .brand{color:#7CCBFF;font-weight:600;letter-spacing:.5px;font-size:13px}h1{margin:4px 0 2px;font-size:26px}.sub{margin:0;color:#C9D6EA}
        h2{font-size:18px;margin:28px 0 10px;border-bottom:2px solid var(--line);padding-bottom:6px}
        table{width:100%;border-collapse:collapse;background:#fff;border:1px solid var(--line);border-radius:10px;overflow:hidden;margin:8px 0}
        th,td{text-align:left;padding:8px 12px;border-top:1px solid var(--line);vertical-align:top}
        .kv th{width:34%;color:var(--muted);font-weight:600}.grid th{background:#EAF2FD;font-size:13px}
        tr.ok td:first-child{border-left:4px solid var(--ok)}tr.warn td:first-child{border-left:4px solid #F28C28}tr.bad td:first-child{border-left:4px solid var(--bad)}tr.info td:first-child{border-left:4px solid var(--info)}
        .score{display:flex;gap:22px;align-items:center;border-radius:14px;padding:20px 24px;background:#fff;border:1px solid var(--line)}
        .score .big{font-size:52px;font-weight:700;line-height:1}.score .big span{font-size:20px;color:var(--muted)}.grade{font-size:20px;font-weight:700}
        .score.ok .big{color:var(--ok)}.score.info .big{color:var(--info)}.score.warn .big{color:var(--warn)}.score.bad .big{color:var(--bad)}
        .checks{display:grid;gap:8px}.check{display:flex;gap:12px;align-items:flex-start;background:#fff;border:1px solid var(--line);border-radius:10px;padding:10px 14px}
        .pill{font-size:12px;font-weight:700;border-radius:999px;padding:2px 10px;white-space:nowrap}
        .ok .pill{background:var(--okb);color:var(--ok)}.info .pill{background:var(--infob);color:var(--info)}.warn .pill{background:var(--warnb);color:var(--warn)}.bad .pill{background:var(--badb);color:var(--bad)}
        .advice{color:var(--blue);font-size:14px;margin-top:3px}
        .contact{color:#C9D6EA;font-size:12.5px;white-space:pre-line;margin-top:2px}
        .verdict{display:flex;gap:12px;align-items:center;background:#fff;border:1px solid var(--line);border-left-width:6px;border-radius:12px;padding:14px 18px;margin-bottom:6px}
        .verdict.ok{border-left-color:var(--ok)}.verdict.warn{border-left-color:#F28C28}.verdict.bad{border-left-color:var(--bad)}.verdict.info{border-left-color:var(--info)}
        .cards{display:grid;grid-template-columns:repeat(auto-fit,minmax(200px,1fr));gap:10px}
        .card{background:#fff;border:1px solid var(--line);border-top-width:4px;border-radius:10px;padding:10px 14px}.card .ct{font-weight:700;margin-bottom:4px}.card .cv{font-size:14px;margin-top:6px}
        .card.ok{border-top-color:var(--ok)}.card.warn{border-top-color:#F28C28}.card.bad{border-top-color:var(--bad)}.card.info{border-top-color:var(--info)}
        p{white-space:pre-line}
        footer{margin-top:30px;color:var(--muted);font-size:13px}
        @media print{body{background:#fff}header,.pill,.card,.verdict,tr{-webkit-print-color-adjust:exact;print-color-adjust:exact}tr,.card,.check{break-inside:avoid}}
        """;
}
