using System.IO;
using System.Text;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Config;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Info;
using AtelierPC.Core.Reports;

namespace AtelierPC.Services;

/// <summary>
/// Contrôle de la génération des rapports, lancé par la compilation automatique
/// (« AtelierPC.exe --controle-rapports dossier ») : produit des rapports d'essai HTML et PDF.
/// Les données sont fictives et le rapport est marqué « SIMULATION ».
/// </summary>
public static class ReportSelfTest
{
    public static int Run(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var now = new DateTime(2026, 12, 14, 10, 30, 0);
            var inputs = new ReportInputs
            {
                Machine = "POSTE-ESSAI",
                Technician = "Contrôle automatique",
                Client = "Client d'essai",
                Folder = "ESSAI-001",
                Notes = "Rapport d'essai généré automatiquement : données fictives.",
                Simulation = true,
                Now = now,
                Brand = new BrandSettings(),
                System = new SystemSnapshot { Manufacturer = "Fabricant", Model = "Modèle d'essai", SerialNumber = "ESSAI", OsCaption = "Windows 11 Professionnel", OsDisplayVersion = "25H2", CpuName = "Processeur d'essai", CpuCores = 8, CpuThreads = 16, RamGb = 16, SystemDriveSizeGb = 1000, SystemDriveFreeGb = 50 },
                Bench = new BenchResults
                {
                    Cpu = new CpuBenchResult { Date = now, SingleThread = 1234, MultiThread = 9876, Threads = 16 },
                    Ram = new RamBenchResult { Date = now, CopyGBps = 21.5, LatencyNs = 78 },
                    Disk = new DiskBenchResult { Date = now, Target = @"C:\AtelierPC_test", SeqReadMBps = 3100, SeqWriteMBps = 2500, Random4kReadIops = 12000, Random4kWriteIops = 30000, Random4kReadIopsQd32 = 250000 },
                    Gpu = new GpuBenchResult { Date = now, Adapter = "Carte graphique d'essai", Gflops = 5400, MaxTemperatureC = 71 },
                    CpuStability = new StabilityResult { Date = now, Minutes = 20, Status = "Reussi", Message = "Aucune erreur.", Detail = "1 234 567 calculs vérifiés", MaxTemperatureC = 78, Load = 100, Limit = 85 },
                    RamStability = new StabilityResult { Date = now, Minutes = 12.5, Status = "Echec", Message = "2 erreurs.", Detail = "8 192 Mio testés · 1 passe", Errors = 2, MaxTemperatureC = 55, Load = 100, Limit = 85 },
                },
                Smart = new DiskHealthSummary
                {
                    Date = now,
                    Disks = [new DiskHealthLine { Number = 0, Model = "SSD d'essai 1 To", Media = "SSD NVMe", Health = DiskHealth.Bon, LifePercent = 97, TemperatureC = 38, IsSystem = true, IsSsd = true, IsNvme = true }],
                },
                Operations = [new SessionLine("10:02:11", "ok", "■ Test du processeur : Réussi · durée 31 s")],
            };
            foreach (var scope in Enum.GetValues<ReportScope>())
            {
                var r = TestReport.Build(scope, inputs);
                var stem = Path.Combine(folder, r.FileStem);
                File.WriteAllText(stem + ".html", r.ToHtml(), new UTF8Encoding(false));
                ReportPdf.Save(r, stem + ".pdf");
            }
            var session = new SessionReport(now, "Client d'essai", "ESSAI-001", "Contrôle automatique", "POSTE-ESSAI", "Fabricant", "Modèle", "ESSAI", "Windows 11", "Observations d'essai.", false, true,
                [new SessionLine("10:02:11", "ok", "■ Test du processeur : Réussi"), new SessionLine("10:05:40", "error", "■ Recherche d'erreurs mémoire : Échec · 2 erreurs")])
            { Company = "FH Informatique 54", BrandLines = "Ligne d'activité\nCoordonnées" };
            ReportPdf.Save(session, Path.Combine(folder, "Intervention_essai.pdf"));
            File.WriteAllText(Path.Combine(folder, "Intervention_essai.html"), session.Render(".html"), new UTF8Encoding(false));
            return 0;
        }
        catch (Exception ex)
        {
            try { File.WriteAllText(Path.Combine(folder, "ERREUR.txt"), ex.ToString()); } catch (IOException) { }
            return 1;
        }
    }
}
