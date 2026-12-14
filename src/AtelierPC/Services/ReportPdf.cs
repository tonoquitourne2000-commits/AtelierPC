using System;
using System.IO;
using AtelierPC.Core.Reports;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace AtelierPC.Services;

public static class ReportPdf
{
    private sealed class Fonts : IFontResolver, IFontResolverMarker
    {
        public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic)
        {
            return new FontResolverInfo(bold ? "Bold" : "Regular");
        }

        public byte[] GetFont(string faceName)
        {
            return File.ReadAllBytes(OperatingSystem.IsWindows() ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), (faceName == "Bold") ? "segoeuib.ttf" : "segoeui.ttf") : ("/usr/share/fonts/truetype/dejavu/DejaVuSans" + ((faceName == "Bold") ? "-Bold" : "") + ".ttf"));
        }
    }

    private static readonly object Gate;

    static ReportPdf()
    {
        Gate = new object();
        GlobalFontSettings.FontResolver = new Fonts();
    }

    public static void Save(SessionReport r, string file)
    {
        lock (Gate)
        {
            PdfDocument doc = new PdfDocument();
            XFont normal;
            XFont heading;
            XSolidBrush ink;
            XGraphics g;
            int y;
            try
            {
                doc.Info.Title = "FH Informatique 54 · " + r.Machine;
                normal = new XFont("Atelier", 10.0);
                heading = new XFont("Atelier", 14.0, XFontStyleEx.Bold);
                ink = new XSolidBrush(XColor.FromArgb(22, 47, 72));
                g = null;
                y = 0;
                Page();
                Write((r.Simulation ? "SIMULATION · " : "") + (r.Technical ? "RAPPORT ATELIER" : "SYNTHÈSE CLIENT"), XBrushes.Teal);
                Write($"Dossier {r.Folder} · {r.Client} · Technicien {r.Technician}\n{r.Machine} · {r.Manufacturer} {r.Model} · {r.Serial} · {r.Windows}", ink);
                Write("Résultats des opérations enregistrées · sans certification globale du matériel", XBrushes.SlateGray);
                if (r.Lines.Length == 0)
                {
                    Write("Aucune opération enregistrée.", XBrushes.SlateGray);
                }
                SessionLine[] lines = r.Lines;
                foreach (SessionLine sessionLine in lines)
                {
                    string text = sessionLine.Time + "   " + sessionLine.Text;
                    Write(text, sessionLine.Kind switch
                    {
                        "ok" => (XBrush)XBrushes.DarkGreen, 
                        "warn" => XBrushes.DarkOrange, 
                        "error" => XBrushes.DarkRed, 
                        _ => ink, 
                    });
                }
                Write("\nObservations et recommandations", XBrushes.Teal);
                Write(r.Notes, ink);
                g.Dispose();
                doc.Save(file);
            }
            finally
            {
                if (doc != null)
                {
                    ((IDisposable)doc).Dispose();
                }
            }
            void Page()
            {
                g?.Dispose();
                PdfPage pdfPage = doc.AddPage();
                pdfPage.Size = PageSize.A4;
                g = XGraphics.FromPdfPage(pdfPage);
                g.DrawString("FH Informatique 54", heading, XBrushes.DarkBlue, 42.0, 45.0);
                g.DrawString("Récupération de données – Diagnostic informatique", normal, ink, 42.0, 64.0);
                g.DrawString("Sur rendez-vous : 8h00 – 22h30     ·     Contact de préférence par SMS : 06 17 28 33 76", normal, ink, 42.0, 80.0);
                g.DrawLine(XPens.Teal, 42.0, 92.0, 550.0, 92.0);
                g.DrawString($"Page {doc.PageCount}    ·    {r.Date:dd/MM/yyyy HH:mm}    ·    {r.Machine}", normal, ink, 42.0, 812.0);
                y = 116;
            }
            void Write(string text2, XBrush brush)
            {
                string[] array = text2.Replace("\r", "").Split('\n');
                for (int j = 0; j < array.Length; j++)
                {
                    string text3 = array[j];
                    do
                    {
                        if (y > 780)
                        {
                            Page();
                        }
                        int num = Math.Min(110, text3.Length);
                        while (num > 1 && g.MeasureString(text3.Substring(0, num), normal).Width > 504.0)
                        {
                            num--;
                        }
                        if (num < text3.Length && char.IsHighSurrogate(text3[num - 1]))
                        {
                            num--;
                        }
                        if (num < text3.Length)
                        {
                            int num2 = text3.LastIndexOf(' ', num);
                            if (num2 > num / 2)
                            {
                                num = num2;
                            }
                        }
                        if (num > 0)
                        {
                            g.DrawString(text3.Substring(0, num), normal, brush, 42.0, y);
                        }
                        string text4 = text3;
                        int num3 = num;
                        text3 = text4.Substring(num3, text4.Length - num3).TrimStart();
                        y += 15;
                    }
                    while (text3.Length > 0);
                }
            }
        }
    }
}
