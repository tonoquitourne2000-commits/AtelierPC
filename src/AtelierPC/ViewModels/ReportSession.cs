using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AtelierPC.Core.Info;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Reports;

namespace AtelierPC.ViewModels;

public sealed class ReportSession(MainViewModel main)
{
    private readonly List<LiveLogLine> journal = new List<LiveLogLine>();

    private DateTime? start;

    public string Filter { get; set; } = "";

    public MainViewModel Main => main;

    public string Client { get; set; } = "";

    public string Folder { get; set; } = "";

    public string Notes { get; set; } = "";

    public bool Technical { get; set; }

    public string Root => Path.Combine(Main.Services.Paths.ReportsDir, "Historique");

    public SessionReport Snapshot(bool? technical = null, bool full = false)
    {
        bool detail = technical ?? Technical;
        SystemSnapshot system = Main.System;
        return new SessionReport(DateTime.Now, Client, Folder, Main.Technician, Main.MachineName, system?.Manufacturer, system?.Model, system?.SerialNumber, system?.OsCaption, Notes, detail, Main.IsSimulation, (from l in journal
            where (detail || l.Text.StartsWith("■ ")) && (full || l.Action.Contains(Filter.Trim(), StringComparison.OrdinalIgnoreCase))
            select new SessionLine(l.Time, l.Kind, l.Text)).ToArray());
    }

    public void Add(LogEntry e, LiveLogLine line)
    {
        if (e.Level == LogLevel.Start)
        {
            start = e.Time;
        }
        if (e.Level == LogLevel.End && start.HasValue)
        {
            line = line with
            {
                Text = line.Text + $" · début {start:HH:mm:ss} · durée {e.Time - start.Value:g}"
            };
        }
        journal.Add(line);
        if (e.Level == LogLevel.End)
        {
            start = null;
            SessionReport report = Snapshot(false) with
            {
                Lines = new SessionLine[1]
                {
                    new SessionLine(line.Time, line.Kind, line.Text)
                },
                Notes = ""
            };
            Persist(report);
        }
    }

    public async Task Persist(SessionReport report)
    {
        try
        {
            string root = Root;
            await Task.Run(() =>
            {
                Directory.CreateDirectory(root);
                string text = Path.Combine(root, $"{report.Date:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.json");
                File.WriteAllText(text + ".tmp", report.Render(".json"));
                File.Move(text + ".tmp", text);
            });
        }
        catch (Exception ex)
        {
            Main.Services.Logger.Write(LogLevel.Warn, "Historique", ex.Message);
        }
    }

    public void Reset()
    {
        string text = (Filter = "");
        string text3 = (Notes = text);
        string client = (Folder = text3);
        Client = client;
        journal.Clear();
        Main.LiveLog.Clear();
    }
}
