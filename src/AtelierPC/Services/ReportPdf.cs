using System.IO;
using AtelierPC.Core.Reports;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace AtelierPC.Services;

/// <summary>
/// Rapports PDF A4 (PDFsharp, licence MIT) : même contenu que les rapports HTML,
/// avec en-tête de l'atelier, tableaux, pastilles d'état et numéros de page.
/// </summary>
public static class ReportPdf
{
    /// <summary>Polices Segoe UI de Windows (Arial en secours), embarquées dans le PDF.</summary>
    private sealed class WindowsFonts : IFontResolver
    {
        public FontResolverInfo? ResolveTypeface(string familyName, bool bold, bool italic) => new(bold ? "Bold" : "Regular");

        public byte[]? GetFont(string faceName)
        {
            var dir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            foreach (var name in faceName == "Bold" ? new[] { "segoeuib.ttf", "arialbd.ttf" } : new[] { "segoeui.ttf", "arial.ttf" })
            {
                var path = Path.Combine(dir, name);
                if (File.Exists(path)) return File.ReadAllBytes(path);
            }
            throw new FileNotFoundException("Police Segoe UI ou Arial introuvable dans Windows\\Fonts : PDF impossible.");
        }
    }

    private static readonly object Gate = new();

    static ReportPdf() => GlobalFontSettings.FontResolver = new WindowsFonts();

    private static readonly XColor Navy = XColor.FromArgb(1, 21, 53);
    private static readonly XColor Ink = XColor.FromArgb(11, 27, 51);
    private static readonly XColor Muted = XColor.FromArgb(74, 93, 120);
    private static readonly XColor Line = XColor.FromArgb(217, 226, 239);
    private static readonly XColor HeadBg = XColor.FromArgb(234, 242, 253);

    private static (XColor Fg, XColor Bg) Colors(CheckStatus? s) => s switch
    {
        CheckStatus.Ok => (XColor.FromArgb(20, 102, 63), XColor.FromArgb(227, 245, 236)),
        CheckStatus.Attention => (XColor.FromArgb(138, 69, 0), XColor.FromArgb(255, 241, 227)),
        CheckStatus.Probleme => (XColor.FromArgb(163, 22, 31), XColor.FromArgb(253, 231, 233)),
        CheckStatus.Info => (XColor.FromArgb(11, 74, 140), XColor.FromArgb(227, 238, 252)),
        _ => (Muted, XColor.FromArgb(243, 246, 251)),
    };

    /// <summary>Rapport de tests (complet ou par composant).</summary>
    public static void Save(TestReport r, string file)
    {
        lock (Gate)
        {
            using var w = new Writer((r.Simulation ? "SIMULATION · " : "") + r.Title, r.Subtitle, r.Company, r.BrandLines, r.Generated);
            w.Verdict(r.Status, r.Verdict);
            w.Heading("Poste");
            w.KeyValues(r.Identity);
            if (r.Sections.Count > 1)
            {
                w.Heading("Synthèse par composant");
                w.Table(["Composant", "Conclusion", "État"], [3, 6, 2],
                    r.Sections.Select(s => new ReportRow([s.Title, s.Verdict, HtmlReport.Label(s.Status)], s.Status)), pillLast: true);
            }
            w.Heading("Anomalies");
            if (r.Anomalies.Count == 0) w.Paragraph("Aucune anomalie dans les tests réalisés.");
            else w.Table(["Élément", "Constat", "État"], [3, 6, 2],
                r.Anomalies.Select(a => new ReportRow([$"{a.Category} · {a.Title}", string.IsNullOrWhiteSpace(a.Advice) ? a.Detail : $"{a.Detail}\n→ {a.Advice}", HtmlReport.Label(a.Status)], a.Status)), pillLast: true);
            foreach (var s in r.Sections)
            {
                w.Heading($"{s.Title} · {s.Verdict}");
                if (s.Rows.Count == 0) w.Paragraph("Aucun résultat enregistré.");
                else w.Table(s.Headers ?? ["Date", "Test", "Résultat", "Temp. max.", "État"], [2.2, 3, 6.2, 1.8, 2.2], s.Rows, pillLast: true);
                if (!string.IsNullOrWhiteSpace(s.Note)) w.Paragraph(s.Note, Muted, 8.5);
            }
            if (r.Operations.Count > 0)
            {
                w.Heading("Opérations de la session");
                w.Table(["Heure", "Opération"], [1.3, 10], r.Operations.Select(o => new ReportRow([o.Time, o.Text], TestReport.KindStatus(o.Kind))), pillLast: false);
            }
            if (!string.IsNullOrWhiteSpace(r.Notes))
            {
                w.Heading("Observations et recommandations");
                w.Paragraph(r.Notes);
            }
            w.Save(file, $"Rapport généré par AtelierPC le {r.Generated:dd/MM/yyyy à HH:mm}");
        }
    }

    /// <summary>Synthèse d'intervention (extrait du journal de session).</summary>
    public static void Save(SessionReport r, string file)
    {
        lock (Gate)
        {
            string Value(string? s) => string.IsNullOrWhiteSpace(s) ? "Non disponible" : s;
            var title = (r.Simulation ? "SIMULATION · " : "") + (r.Technical ? "Journal technique d'intervention" : "Synthèse d'intervention");
            using var w = new Writer(title, $"{r.Machine} · {r.Date:dd/MM/yyyy HH:mm}", string.IsNullOrWhiteSpace(r.Company) ? "AtelierPC" : r.Company, r.BrandLines, r.Date);
            w.KeyValues(
            [
                ("Dossier", Value(r.Folder)), ("Client", Value(r.Client)), ("Technicien", Value(r.Technician)),
                ("Poste", $"{r.Machine} · {Value(r.Manufacturer)} {r.Model}".Trim()), ("Numéro de série", Value(r.Serial)), ("Windows", Value(r.Windows)),
            ]);
            w.Paragraph("Résultats des opérations enregistrées dans le journal, sans certification globale du matériel.", Muted, 8.5);
            if (r.Lines.Length == 0) w.Paragraph("Aucune opération enregistrée.");
            else w.Table(["Heure", "Opération"], [1.3, 10], r.Lines.Select(l => new ReportRow([l.Time, l.Text], TestReport.KindStatus(l.Kind))), pillLast: false);
            if (!string.IsNullOrWhiteSpace(r.Notes))
            {
                w.Heading("Observations et recommandations");
                w.Paragraph(r.Notes);
            }
            w.Save(file, $"Généré par AtelierPC le {r.Date:dd/MM/yyyy à HH:mm}");
        }
    }

    /// <summary>Mise en page simple : texte, tableaux à lignes de hauteur variable, sauts de page automatiques.</summary>
    private sealed class Writer : IDisposable
    {
        private const double Left = 42, Right = 553, Top = 48, Bottom = 800, Width = Right - Left;
        private readonly PdfDocument _doc = new();
        private readonly XFont _body = new("Atelier", 9.5);
        private readonly XFont _bold = new("Atelier", 9.5, XFontStyleEx.Bold);
        private readonly XFont _small = new("Atelier", 8);
        private readonly XFont _h2 = new("Atelier", 12.5, XFontStyleEx.Bold);
        private readonly string _shortTitle;
        private XGraphics? _g;
        private double _y;

        public Writer(string title, string subtitle, string company, string brandLines, DateTime date)
        {
            _doc.Info.Title = $"{company} · {title}";
            _doc.Info.Author = company;
            _shortTitle = $"{company} · {title} · {date:dd/MM/yyyy HH:mm}";
            NewPage();
            // En-tête de la première page
            var lines = brandLines.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            double h = 74 + lines.Length * 11;
            G.DrawRectangle(new XSolidBrush(Navy), Left, _y, Width, h);
            G.DrawString(company, new XFont("Atelier", 10, XFontStyleEx.Bold), new XSolidBrush(XColor.FromArgb(124, 203, 255)), Left + 16, _y + 20);
            double y = _y + 33;
            foreach (var l in lines) { G.DrawString(l, _small, new XSolidBrush(XColor.FromArgb(201, 214, 234)), Left + 16, y); y += 11; }
            G.DrawString(title, new XFont("Atelier", 17, XFontStyleEx.Bold), XBrushes.White, Left + 16, y + 16);
            G.DrawString(subtitle, _body, new XSolidBrush(XColor.FromArgb(201, 214, 234)), Left + 16, y + 32);
            _y += h + 14;
        }

        private XGraphics G => _g ?? throw new InvalidOperationException("Page PDF non ouverte.");

        private void NewPage()
        {
            _g?.Dispose();
            var page = _doc.AddPage();
            page.Size = PageSize.A4;
            _g = XGraphics.FromPdfPage(page);
            _y = Top;
        }

        private void Need(double height)
        {
            if (_y + height > Bottom) NewPage();
        }

        public void Verdict(CheckStatus status, string text)
        {
            var (fg, bg) = Colors(status);
            var wrapped = Wrap(text, _bold, Width - 110);
            double h = Math.Max(30, wrapped.Count * 13 + 14);
            Need(h);
            G.DrawRectangle(new XSolidBrush(bg), Left, _y, Width, h);
            G.DrawRectangle(new XSolidBrush(fg), Left, _y, 5, h);
            Pill(HtmlReport.Label(status), status, Left + 14, _y + h / 2 - 7);
            double y = _y + (h - wrapped.Count * 13) / 2 + 10;
            foreach (var l in wrapped) { G.DrawString(l, _bold, new XSolidBrush(Ink), Left + 100, y); y += 13; }
            _y += h + 6;
        }

        public void Heading(string text)
        {
            // Un titre n'est jamais laissé seul en bas de page : il part avec l'en-tête et la première ligne de son tableau.
            Need(90);
            _y += 12;
            G.DrawString(text, _h2, new XSolidBrush(Ink), Left, _y + 10);
            _y += 16;
            G.DrawLine(new XPen(Line, 1.2), Left, _y, Right, _y);
            _y += 8;
        }

        public void Paragraph(string text, XColor? color = null, double size = 9.5)
        {
            var font = new XFont("Atelier", size);
            var brush = new XSolidBrush(color ?? Ink);
            foreach (var l in Wrap(text, font, Width))
            {
                Need(size + 4);
                G.DrawString(l, font, brush, Left, _y + size);
                _y += size + 3.5;
            }
            _y += 4;
        }

        public void KeyValues(IEnumerable<(string Key, string Value)> pairs) =>
            Table(null, [3.2, 8], pairs.Select(p => new ReportRow([p.Key, p.Value])), pillLast: false, boldFirst: true);

        public void Table(IReadOnlyList<string>? headers, double[] weights, IEnumerable<ReportRow> rows, bool pillLast, bool boldFirst = false)
        {
            var total = weights.Sum();
            var widths = weights.Select(x => Width * x / total).ToArray();
            const double pad = 5, lh = 11.5;

            void Header()
            {
                if (headers is null) return;
                double h = 18;
                G.DrawRectangle(new XSolidBrush(HeadBg), Left, _y, Width, h);
                double x = Left;
                for (int i = 0; i < headers.Count && i < widths.Length; i++)
                {
                    G.DrawString(Fit(headers[i], _bold, widths[i] - 2 * pad), _bold, new XSolidBrush(Ink), x + pad, _y + 12.5);
                    x += widths[i];
                }
                _y += h;
            }

            Need(headers is null ? 20 : 40);
            Header();
            foreach (var row in rows)
            {
                var cells = new List<List<string>>();
                for (int i = 0; i < widths.Length; i++)
                {
                    var text = i < row.Cells.Count ? row.Cells[i] : string.Empty;
                    var font = boldFirst && i == 0 ? _bold : _body;
                    cells.Add(pillLast && i == widths.Length - 1 ? [text] : Wrap(text, font, widths[i] - 2 * pad));
                }
                double h = cells.Max(c => c.Count) * lh + 2 * pad;
                if (_y + h > Bottom) { NewPage(); Header(); }
                if (row.Status is { } st) G.DrawRectangle(new XSolidBrush(Colors(st).Fg), Left, _y, 3, h);
                double x = Left;
                for (int i = 0; i < widths.Length; i++)
                {
                    if (pillLast && i == widths.Length - 1 && row.Status is not null)
                        Pill(Fit(cells[i][0], _small, widths[i] - 2 * pad - 8), row.Status, x + pad, _y + pad);
                    else
                    {
                        var font = boldFirst && i == 0 ? _bold : _body;
                        var brush = new XSolidBrush(boldFirst && i == 0 ? Muted : Ink);
                        double y = _y + pad + 9;
                        foreach (var l in cells[i]) { G.DrawString(l, font, brush, x + pad, y); y += lh; }
                    }
                    x += widths[i];
                }
                _y += h;
                G.DrawLine(new XPen(Line, 0.6), Left, _y, Right, _y);
            }
            _y += 6;
        }

        private void Pill(string text, CheckStatus? status, double x, double y)
        {
            var (fg, bg) = Colors(status);
            var w = G.MeasureString(text, _small).Width + 12;
            G.DrawRoundedRectangle(new XSolidBrush(bg), x, y, w, 14, 7, 7);
            G.DrawString(text, new XFont("Atelier", 8, XFontStyleEx.Bold), new XSolidBrush(fg), x + 6, y + 10);
        }

        private string Fit(string text, XFont font, double width)
        {
            if (G.MeasureString(text, font).Width <= width) return text;
            while (text.Length > 1 && G.MeasureString(text + "…", font).Width > width) text = text[..^1];
            return text + "…";
        }

        /// <summary>Découpe en lignes tenant dans la largeur (mots, puis caractères pour les mots trop longs).</summary>
        private List<string> Wrap(string text, XFont font, double width)
        {
            var result = new List<string>();
            foreach (var para in (text ?? string.Empty).Replace("\r", string.Empty).Split('\n'))
            {
                var line = string.Empty;
                foreach (var word in para.Split(' '))
                {
                    var candidate = line.Length == 0 ? word : line + " " + word;
                    if (G.MeasureString(candidate, font).Width <= width) { line = candidate; continue; }
                    if (line.Length > 0) result.Add(line);
                    line = word;
                    while (line.Length > 1 && G.MeasureString(line, font).Width > width)
                    {
                        int n = line.Length - 1;
                        while (n > 1 && G.MeasureString(line[..n], font).Width > width) n--;
                        if (char.IsHighSurrogate(line[n - 1])) n--;
                        result.Add(line[..n]);
                        line = line[n..];
                    }
                }
                result.Add(line);
            }
            return result;
        }

        public void Save(string file, string footer)
        {
            _g?.Dispose();
            _g = null;
            int count = _doc.PageCount;
            for (int i = 0; i < count; i++)
            {
                using var g = XGraphics.FromPdfPage(_doc.Pages[i], XGraphicsPdfPageOptions.Append);
                var brush = new XSolidBrush(Muted);
                g.DrawLine(new XPen(Line, 0.6), Left, 815, Right, 815);
                g.DrawString(i == 0 ? footer : _shortTitle, _small, brush, Left, 827);
                var page = $"Page {i + 1} / {count}";
                g.DrawString(page, _small, brush, Right - g.MeasureString(page, _small).Width, 827);
            }
            var dir = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tmp = file + ".tmp";
            _doc.Save(tmp);
            File.Move(tmp, file, overwrite: true);
        }

        public void Dispose()
        {
            _g?.Dispose();
            _doc.Dispose();
        }
    }
}
