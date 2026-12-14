using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace AtelierPC.Core.Reports;

public sealed class HtmlReport
{
	private readonly StringBuilder _body = new StringBuilder();

	private readonly string _title;

	private const string Style = ":root{--navy:#011535;--blue:#0058A8;--ok:#14663F;--okb:#E3F5EC;--info:#0B4A8C;--infob:#E3EEFC;--warn:#8A4500;--warnb:#FFF1E3;--bad:#A3161F;--badb:#FDE7E9;--line:#D9E2EF;--muted:#4A5D78}\n*{box-sizing:border-box}body{margin:0;background:#F3F6FB;color:#0B1B33;font:15px/1.5 \"Segoe UI\",system-ui,sans-serif}\nmain{max-width:1000px;margin:0 auto;padding:28px 24px 40px}\nheader{background:var(--navy);color:#FAFAFC;border-radius:14px;padding:22px 26px;margin-bottom:22px}\n.brand{color:#7CCBFF;font-weight:600;letter-spacing:.5px;font-size:13px}h1{margin:4px 0 2px;font-size:26px}.sub{margin:0;color:#C9D6EA}\nh2{font-size:18px;margin:28px 0 10px;border-bottom:2px solid var(--line);padding-bottom:6px}\ntable{width:100%;border-collapse:collapse;background:#fff;border:1px solid var(--line);border-radius:10px;overflow:hidden;margin:8px 0}\nth,td{text-align:left;padding:8px 12px;border-top:1px solid var(--line);vertical-align:top}\n.kv th{width:34%;color:var(--muted);font-weight:600}.grid th{background:#EAF2FD;font-size:13px}\ntr.ok td:first-child{border-left:4px solid var(--ok)}tr.warn td:first-child{border-left:4px solid #F28C28}tr.bad td:first-child{border-left:4px solid var(--bad)}tr.info td:first-child{border-left:4px solid var(--info)}\n.score{display:flex;gap:22px;align-items:center;border-radius:14px;padding:20px 24px;background:#fff;border:1px solid var(--line)}\n.score .big{font-size:52px;font-weight:700;line-height:1}.score .big span{font-size:20px;color:var(--muted)}.grade{font-size:20px;font-weight:700}\n.score.ok .big{color:var(--ok)}.score.info .big{color:var(--info)}.score.warn .big{color:var(--warn)}.score.bad .big{color:var(--bad)}\n.checks{display:grid;gap:8px}.check{display:flex;gap:12px;align-items:flex-start;background:#fff;border:1px solid var(--line);border-radius:10px;padding:10px 14px}\n.pill{font-size:12px;font-weight:700;border-radius:999px;padding:2px 10px;white-space:nowrap}\n.ok .pill{background:var(--okb);color:var(--ok)}.info .pill{background:var(--infob);color:var(--info)}.warn .pill{background:var(--warnb);color:var(--warn)}.bad .pill{background:var(--badb);color:var(--bad)}\n.advice{color:var(--blue);font-size:14px;margin-top:3px}\nfooter{margin-top:30px;color:var(--muted);font-size:13px}\n@media print{body{background:#fff}header{-webkit-print-color-adjust:exact;print-color-adjust:exact}}";

	public HtmlReport(string title, string subtitle, string brand)
	{
		_title = title;
		_body.Append("<header><div class=\"brand\">").Append(E(brand)).Append("</div><h1>")
			.Append(E(title))
			.Append("</h1><p class=\"sub\">")
			.Append(E(subtitle))
			.Append("</p></header>");
	}

	public static string E(string? s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return string.Empty;
		}
		StringBuilder stringBuilder = new StringBuilder(s.Length + 16);
		foreach (char c in s)
		{
			switch (c)
			{
			case '&':
				stringBuilder.Append("&amp;");
				continue;
			case '<':
				stringBuilder.Append("&lt;");
				continue;
			case '>':
				stringBuilder.Append("&gt;");
				continue;
			case '"':
				stringBuilder.Append("&quot;");
				continue;
			case '\'':
				stringBuilder.Append("&#39;");
				continue;
			}
			bool flag = !char.IsControl(c);
			if (!flag)
			{
				bool flag2 = ((c == '\t' || c == '\n') ? true : false);
				flag = flag2;
			}
			if (flag)
			{
				stringBuilder.Append(c);
			}
		}
		return stringBuilder.ToString();
	}

	public static string Label(CheckStatus s)
	{
		return s switch
		{
			CheckStatus.Ok => "OK", 
			CheckStatus.Info => "Info", 
			CheckStatus.Attention => "Attention", 
			_ => "Problème", 
		};
	}

	private static string Css(CheckStatus s)
	{
		return s switch
		{
			CheckStatus.Ok => "ok", 
			CheckStatus.Info => "info", 
			CheckStatus.Attention => "warn", 
			_ => "bad", 
		};
	}

	public HtmlReport Score(int score, string grade, string comment)
	{
		string value;
		if (score >= 85)
		{
			value = "ok";
		}
		else if (score >= 70)
		{
			value = "info";
		}
		else
		{
			value = ((score >= 50) ? "warn" : "bad");
		}
		_body.Append("<section class=\"score ").Append(value).Append("\"><div class=\"big\">")
			.Append(score)
			.Append("<span>/100</span></div><div><div class=\"grade\">")
			.Append(E(grade))
			.Append("</div><p>")
			.Append(E(comment))
			.Append("</p></div></section>");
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
		foreach (var (s, text) in pairs)
		{
			if (!string.IsNullOrWhiteSpace(text))
			{
				_body.Append("<tr><th>").Append(E(s)).Append("</th><td>")
					.Append(E(text))
					.Append("</td></tr>");
			}
		}
		_body.Append("</table>");
		return this;
	}

	public HtmlReport Table(IReadOnlyList<string> headers, IEnumerable<(IReadOnlyList<string> Cells, CheckStatus? Status)> rows)
	{
		_body.Append("<table class=\"grid\"><tr>");
		foreach (string header in headers)
		{
			_body.Append("<th>").Append(E(header)).Append("</th>");
		}
		_body.Append("</tr>");
		foreach (var row in rows)
		{
			IReadOnlyList<string> item = row.Cells;
			CheckStatus? item2 = row.Status;
			StringBuilder body = _body;
			string value;
			if (item2.HasValue)
			{
				CheckStatus valueOrDefault = item2.GetValueOrDefault();
				value = "<tr class=\"" + Css(valueOrDefault) + "\">";
			}
			else
			{
				value = "<tr>";
			}
			body.Append(value);
			foreach (string item3 in item)
			{
				_body.Append("<td>").Append(E(item3)).Append("</td>");
			}
			_body.Append("</tr>");
		}
		_body.Append("</table>");
		return this;
	}

	public HtmlReport Checks(IEnumerable<CheckItem> checks)
	{
		_body.Append("<div class=\"checks\">");
		foreach (CheckItem check in checks)
		{
			_body.Append("<div class=\"check ").Append(Css(check.Status)).Append("\"><span class=\"pill\">")
				.Append(E(Label(check.Status)))
				.Append("</span><div><b>")
				.Append(E(check.Title))
				.Append("</b><div>")
				.Append(E(check.Detail))
				.Append("</div>");
			if (!string.IsNullOrWhiteSpace(check.Advice))
			{
				_body.Append("<div class=\"advice\">").Append(E(check.Advice)).Append("</div>");
			}
			_body.Append("</div></div>");
		}
		_body.Append("</div>");
		return this;
	}

	public void SurfaceMap(byte[] zones)
	{
		string[] array = new string[5] { "#b6c1cb", "#16875a", "#f0ac36", "#e36c19", "#bc2847" };
		_body.Append("<h2>Surface · pire résultat observé par zone</h2><p>Gris · non lue / vert · moins de 200 ms / jaune · 200 à 999 ms / orange · au moins 1 seconde / rouge · erreur. Une zone peut être partiellement lue.</p><div style='display:grid;grid-template-columns:repeat(32,1fr);gap:2px;print-color-adjust:exact'>");
		for (int i = 0; i < zones.Length; i++)
		{
			StringBuilder body = _body;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(59, 2, body);
			handler.AppendLiteral("<span title='Zone ");
			handler.AppendFormatted(i + 1);
			handler.AppendLiteral("' style='height:13px;background:");
			handler.AppendFormatted(array[zones[i]]);
			handler.AppendLiteral("'></span>");
			body.Append(ref handler);
		}
		_body.Append("</div>");
	}

	public string Build(DateTime generated)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("<!DOCTYPE html><html lang=\"fr\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>").Append(E(_title)).Append("</title><style>")
			.Append(":root{--navy:#011535;--blue:#0058A8;--ok:#14663F;--okb:#E3F5EC;--info:#0B4A8C;--infob:#E3EEFC;--warn:#8A4500;--warnb:#FFF1E3;--bad:#A3161F;--badb:#FDE7E9;--line:#D9E2EF;--muted:#4A5D78}\n*{box-sizing:border-box}body{margin:0;background:#F3F6FB;color:#0B1B33;font:15px/1.5 \"Segoe UI\",system-ui,sans-serif}\nmain{max-width:1000px;margin:0 auto;padding:28px 24px 40px}\nheader{background:var(--navy);color:#FAFAFC;border-radius:14px;padding:22px 26px;margin-bottom:22px}\n.brand{color:#7CCBFF;font-weight:600;letter-spacing:.5px;font-size:13px}h1{margin:4px 0 2px;font-size:26px}.sub{margin:0;color:#C9D6EA}\nh2{font-size:18px;margin:28px 0 10px;border-bottom:2px solid var(--line);padding-bottom:6px}\ntable{width:100%;border-collapse:collapse;background:#fff;border:1px solid var(--line);border-radius:10px;overflow:hidden;margin:8px 0}\nth,td{text-align:left;padding:8px 12px;border-top:1px solid var(--line);vertical-align:top}\n.kv th{width:34%;color:var(--muted);font-weight:600}.grid th{background:#EAF2FD;font-size:13px}\ntr.ok td:first-child{border-left:4px solid var(--ok)}tr.warn td:first-child{border-left:4px solid #F28C28}tr.bad td:first-child{border-left:4px solid var(--bad)}tr.info td:first-child{border-left:4px solid var(--info)}\n.score{display:flex;gap:22px;align-items:center;border-radius:14px;padding:20px 24px;background:#fff;border:1px solid var(--line)}\n.score .big{font-size:52px;font-weight:700;line-height:1}.score .big span{font-size:20px;color:var(--muted)}.grade{font-size:20px;font-weight:700}\n.score.ok .big{color:var(--ok)}.score.info .big{color:var(--info)}.score.warn .big{color:var(--warn)}.score.bad .big{color:var(--bad)}\n.checks{display:grid;gap:8px}.check{display:flex;gap:12px;align-items:flex-start;background:#fff;border:1px solid var(--line);border-radius:10px;padding:10px 14px}\n.pill{font-size:12px;font-weight:700;border-radius:999px;padding:2px 10px;white-space:nowrap}\n.ok .pill{background:var(--okb);color:var(--ok)}.info .pill{background:var(--infob);color:var(--info)}.warn .pill{background:var(--warnb);color:var(--warn)}.bad .pill{background:var(--badb);color:var(--bad)}\n.advice{color:var(--blue);font-size:14px;margin-top:3px}\nfooter{margin-top:30px;color:var(--muted);font-size:13px}\n@media print{body{background:#fff}header{-webkit-print-color-adjust:exact;print-color-adjust:exact}}")
			.Append("</style></head><body><main>")
			.Append(_body)
			.Append("<footer>Rapport généré par AtelierPC le ")
			.Append(E(generated.ToString("dd'/'MM'/'yyyy 'à' HH:mm", CultureInfo.InvariantCulture)))
			.Append(". Analyse en lecture seule.</footer>")
			.Append("</main></body></html>");
		return stringBuilder.ToString();
	}

	public string Save(string path, DateTime generated)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path));
		File.WriteAllText(path, Build(generated), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		return path;
	}
}
