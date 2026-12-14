using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Logging;
using AtelierPC.Core.Model;

namespace AtelierPC.Services;

/// <summary>Carte graphique proposée pour les tests (index DXGI et nom).</summary>
public sealed record AdapterChoice(uint Index, string Label);

/// <summary>Paramètres d'un test de stabilité (un ou plusieurs composants).</summary>
/// <param name="Cpu">Charger le processeur (calcul vérifié).</param>
/// <param name="Ram">Tester la mémoire (écriture puis relecture de motifs).</param>
/// <param name="Gpu">Carte graphique à charger (calcul vérifié par relecture), ou null.</param>
/// <param name="LargeGpuBuffer">Relire 32 Mio au lieu de 1 Mio à chaque cycle graphique (sollicite davantage la mémoire vidéo).</param>
/// <param name="Minutes">Durée ; 0 = jusqu'à l'arrêt manuel.</param>
/// <param name="Load">Charge visée en % (réduite automatiquement près du seuil de température).</param>
/// <param name="Core">Fil logique imposé (−1 = tous les fils).</param>
/// <param name="Amount">Quantité de mémoire : « 25% », « 50% », « Maximum » ou un nombre de Mio.</param>
/// <param name="Passes">Passes mémoire ; 0 = en boucle pendant la durée choisie.</param>
/// <param name="Patterns">Motifs mémoire (indices de <see cref="Stability.PatternNames"/>).</param>
/// <param name="StopOnFirstError">Arrêter le test mémoire à la première erreur.</param>
/// <param name="Limit">Seuil de température en °C (40 à 90) : au-delà, arrêt immédiat.</param>
/// <param name="ReadFile">Fichier existant relu en boucle (charge disque en lecture seule), ou null.</param>
public sealed record StressPlan(bool Cpu, bool Ram, AdapterChoice? Gpu, bool LargeGpuBuffer, int Minutes, int Load, int Core,
    string Amount, int Passes, int[] Patterns, bool StopOnFirstError, int Limit, string? ReadFile)
{
    public string Components => string.Join(" + ", new[]
    {
        Cpu ? "processeur" : null, Ram ? "mémoire" : null, Gpu is null ? null : "carte graphique", ReadFile is null ? null : "lecture disque",
    }.Where(s => s is not null));
}

/// <summary>État d'un test en cours, publié chaque seconde.</summary>
public sealed record StressSnapshot
{
    public TimeSpan Elapsed { get; init; }
    public double? Percent { get; init; }
    public string Remaining { get; init; } = "";
    public long CpuCycles { get; init; }
    public long RamPasses { get; init; }
    public long RamCheckedMiB { get; init; }
    public long GpuFrames { get; init; }
    public long Errors { get; init; }
    public string LastError { get; init; } = "";
    public string Phase { get; init; } = "";
    public int Ceiling { get; init; }
    public double? MaxTemperature { get; init; }
    public double? CpuTemperature { get; init; }
    public double? GpuTemperature { get; init; }
    public double? CpuLoad { get; init; }
    public double? GpuLoad { get; init; }
    public double? VramUsedMiB { get; init; }
    public long RamTotalMiB { get; init; }
    public long RamFreeMiB { get; init; }
    public double? PeakClockMHz { get; init; }
    public string Note { get; init; } = "";
    public IReadOnlyList<double> Curve { get; init; } = Array.Empty<double>();
}

/// <summary>Résultat d'un test de stabilité.</summary>
public sealed record StressOutcome(ActionResult Result, StressSnapshot Last, string TracePath, DateTime Start, TimeSpan Duration,
    double? MinTemperature, double? AverageTemperature, double? MaxTemperature, int TestedRamMiB);

/// <summary>
/// Moteur du test de stabilité : démarre les charges vérifiées, surveille les températures chaque seconde
/// (arrêt immédiat au seuil, charge réduite à l'approche), écoute les erreurs matérielles de Windows
/// (WHEA-Logger, réinitialisation du pilote graphique 4101) et écrit une trace dans les rapports.
/// Aucune charge ne démarre si les températures nécessaires ne sont pas lisibles.
/// </summary>
public sealed class StressRunner
{
    private readonly SensorService _sensors;
    private readonly AppLogger _log;

    public StressRunner(SensorService sensors, AppLogger log)
    {
        _sensors = sensors;
        _log = log;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint Load;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx status);

    [DllImport("kernel32.dll")]
    private static extern nint GetCurrentThread();

    [DllImport("kernel32.dll")]
    private static extern nuint SetThreadAffinityMask(nint thread, nuint mask);

    /// <summary>Mémoire physique totale et disponible, en Mio.</summary>
    public static (long Total, long Free) PhysicalMemory()
    {
        var s = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref s)) throw new IOException("Mémoire physique illisible.");
        return ((long)(s.TotalPhys >> 20), (long)(s.AvailPhys >> 20));
    }

    private static bool IsLoadSensor(SensorSample s) => s.Type == "Load";

    public async Task<StressOutcome> RunAsync(StressPlan p, string traceFolder, string header, IProgress<StressSnapshot> progress, CancellationToken outer)
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(outer);
        var token = cancel.Token;
        var state = new Stability { Ceiling = Math.Min(15, p.Load) }; // démarrage progressif
        var jobs = new List<Task>();
        string problem = "";
        var watch = new Stopwatch();
        var started = DateTime.Now;
        var temperatures = new Queue<double>();
        double min = double.MaxValue, max = 0, sum = 0, peakClock = 0;
        int count = 0;
        bool finished = false;
        var last = new StressSnapshot();
        string config = JsonSerializer.Serialize(p);
        var mem = PhysicalMemory();
        int ramMiB = p.Ram ? Stability.MemoryMiB(mem.Free, p.Amount) : 0;
        int workers = p.Cpu ? (p.Core >= 0 ? 1 : Environment.ProcessorCount) : 0;

        Directory.CreateDirectory(traceFolder);
        string trace = Path.Combine(traceFolder, $"Stabilite_{started:HHmmss_fff}.partial");
        await File.WriteAllTextAsync(trace, $"{header}\n{config}\n", CancellationToken.None).ConfigureAwait(false);

        void Fail(string message)
        {
            Interlocked.CompareExchange(ref problem, message, "");
            cancel.Cancel();
        }

        void Start(Action body) => jobs.Add(Task.Factory.StartNew(() =>
        {
            try { body(); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex) { Fail(ex.Message); }
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default));

        EventLogWatcher? events = null;
        try
        {
            // Erreurs matérielles signalées par Windows pendant le test : arrêt de précaution.
            try
            {
                events = new EventLogWatcher(new EventLogQuery("System", PathType.LogName,
                    "*[System[Provider[@Name='Microsoft-Windows-WHEA-Logger'] or (Provider[@Name='Display'] and EventID=4101)]]"));
                events.EventRecordWritten += (_, a) =>
                {
                    using var record = a.EventRecord;
                    if (!token.IsCancellationRequested)
                        Fail(record is null ? "Surveillance des erreurs système interrompue." : record.ProviderName == "Display"
                            ? "Le pilote graphique a cessé de répondre puis a été réinitialisé (événement Display 4101)."
                            : $"Erreur matérielle signalée par Windows (WHEA, événement {record.Id}).");
                };
                events.Enabled = true;
            }
            catch (Exception ex)
            {
                _log.Write(LogLevel.Warn, "Stabilité", $"Surveillance des erreurs matérielles indisponible : {ex.Message}");
            }

            if (!await _sensors.EnsureOpenAsync().WaitAsync(TimeSpan.FromSeconds(20), token).ConfigureAwait(false))
                throw new IOException("Capteurs indisponibles : aucune charge n'est lancée sans surveillance des températures.");

            var required = new HashSet<string>();
            if (p.Cpu || p.Ram) required.Add("cpu");
            string? directGpuId = null, sharedGpuId = null;
            bool running = false;

            while (!token.IsCancellationRequested)
            {
                var all = await Task.Run(_sensors.Read, token).WaitAsync(TimeSpan.FromSeconds(5), token).ConfigureAwait(false);
                var temps = all.Where(s => s.Type == "Temperature" && ThermalGuard.Absolute(s.Name) && s.Value is > 0 and < 150
                                           && s.HardwareKind is "cpu" or "gpu" or "ram").ToList();

                if (p.Gpu is { } gpu)
                {
                    var direct = temps.FirstOrDefault(t => t.HardwareKind == "gpu" && t.Hardware.Trim().Equals(gpu.Label, StringComparison.OrdinalIgnoreCase));
                    var shared = temps.FirstOrDefault(t => t.HardwareKind == "cpu" && ThermalGuard.SharedPackage(gpu.Label, t.Hardware, t.Name));
                    bool gpuAlive = all.Any(t => t.HardwareKind == "gpu" && t.Hardware.Trim().Equals(gpu.Label, StringComparison.OrdinalIgnoreCase) && t.Value.HasValue);
                    if (!running)
                    {
                        if (direct is not null) directGpuId = direct.Id;
                        else if (shared is not null && gpuAlive)
                        {
                            sharedGpuId = shared.Id;
                            _log.Write(LogLevel.Warn, "Stabilité", $"{gpu.Label} : carte intégrée sans sonde propre, surveillance du boîtier processeur (même puce).");
                        }
                        else throw new IOException("Température de la carte graphique indisponible : décochez la carte graphique pour tester les autres composants.");
                    }
                    if (directGpuId is not null && temps.All(t => t.Id != directGpuId)) throw new IOException("Perte de la sonde de température de la carte graphique.");
                    if (sharedGpuId is not null && (shared?.Id != sharedGpuId || !gpuAlive)) throw new IOException("Perte de la surveillance de la carte graphique intégrée.");
                }
                foreach (var kind in required)
                    if (temps.All(t => t.HardwareKind != kind))
                        throw new IOException(kind == "cpu"
                            ? "Température du processeur indisponible (pilote PawnIO absent ?) : charge bloquée par sécurité."
                            : $"Température {kind} indisponible : charge bloquée par sécurité.");
                if (temps.Any(t => t.HardwareKind == "ram")) required.Add("ram");

                double? hottest = temps.Count == 0 ? null : temps.Max(t => (double)t.Value!.Value);
                if (hottest >= p.Limit)
                {
                    var hot = temps.MaxBy(t => t.Value)!;
                    throw new IOException($"Arrêt thermique préventif : {hot.Hardware} {hot.Name} à {hottest:F1} °C (seuil {p.Limit} °C). Laissez refroidir et vérifiez la ventilation.");
                }
                if (hottest is double h) state.Ceiling = ThermalGuard.Adjust(state.Ceiling, p.Load, h, p.Limit);
                token.ThrowIfCancellationRequested();

                if (!running)
                {
                    running = true;
                    watch.Start();
                    if (p.Minutes > 0) cancel.CancelAfter(TimeSpan.FromMinutes(p.Minutes));
                    if (p.Ram) Start(() => state.Memory(ramMiB, p.Passes, p.Load, p.Patterns, p.StopOnFirstError, token));
                    if (p.Gpu is { } g) Start(() => VerifiedGpu.Run(g, p.LargeGpuBuffer, state, token));
                    if (p.ReadFile is { } file)
                        Start(() =>
                        {
                            using var fs = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read);
                            if (fs.Length == 0) throw new IOException("Le fichier choisi est vide.");
                            var buffer = new byte[1 << 20];
                            while (!token.IsCancellationRequested)
                                if (fs.Read(buffer) == 0) fs.Position = 0;
                        });
                    for (int i = 0; i < workers; i++)
                        Start(() =>
                        {
                            if (p.Core >= 0 && SetThreadAffinityMask(GetCurrentThread(), (nuint)1 << p.Core) == 0)
                                throw new IOException("Impossible d'attacher le test au fil logique choisi.");
                            state.Cpu(p.Load, token);
                        });
                }

                if (hottest is double t0)
                {
                    min = Math.Min(min, t0);
                    max = Math.Max(max, t0);
                    sum += t0;
                    count++;
                    temperatures.Enqueue(t0);
                    if (temperatures.Count > 180) temperatures.Dequeue();
                }
                peakClock = Math.Max(peakClock, all.Where(s => s.Type == "Clock" && s.HardwareKind == "cpu" && s.Value > 0).Select(s => (double)s.Value!.Value).DefaultIfEmpty(0).Max());
                var now = PhysicalMemory();
                last = new StressSnapshot
                {
                    Elapsed = watch.Elapsed,
                    Percent = p.Minutes > 0 ? Math.Min(100, watch.Elapsed.TotalMinutes * 100 / p.Minutes) : null,
                    Remaining = p.Minutes == 0 ? "arrêt manuel" : TimeSpan.FromSeconds(Math.Max(0, p.Minutes * 60 - watch.Elapsed.TotalSeconds)).ToString(@"hh\:mm\:ss"),
                    CpuCycles = Interlocked.Read(ref state.Cycles),
                    RamPasses = Interlocked.Read(ref state.Passes),
                    RamCheckedMiB = Interlocked.Read(ref state.CheckedBytes) >> 20,
                    GpuFrames = Interlocked.Read(ref state.Frames),
                    Errors = Interlocked.Read(ref state.Errors),
                    LastError = state.LastError,
                    Phase = state.Phase,
                    Ceiling = state.Ceiling,
                    MaxTemperature = hottest,
                    CpuTemperature = temps.Where(x => x.HardwareKind == "cpu").Select(x => (double?)x.Value).Max(),
                    GpuTemperature = directGpuId is not null ? temps.FirstOrDefault(x => x.Id == directGpuId)?.Value
                                   : sharedGpuId is not null ? temps.FirstOrDefault(x => x.Id == sharedGpuId)?.Value : null,
                    CpuLoad = all.FirstOrDefault(s => s.HardwareKind == "cpu" && IsLoadSensor(s) && s.Name.Contains("total", StringComparison.OrdinalIgnoreCase))?.Value,
                    GpuLoad = p.Gpu is null ? null : all.Where(s => s.HardwareKind == "gpu" && IsLoadSensor(s) && s.Hardware.Trim().Equals(p.Gpu.Label, StringComparison.OrdinalIgnoreCase)).Select(s => (double?)s.Value).Max(),
                    VramUsedMiB = p.Gpu is null ? null : SensorService.VramUsedMiB(all, p.Gpu.Label),
                    RamTotalMiB = now.Total,
                    RamFreeMiB = now.Free,
                    PeakClockMHz = peakClock > 0 ? peakClock : null,
                    Note = sharedGpuId is not null ? "Carte graphique intégrée : température lue sur le boîtier du processeur (même puce)." : "",
                    Curve = temperatures.ToArray(),
                };
                progress.Report(last);
                await File.AppendAllTextAsync(trace,
                    $"{last.Elapsed:hh\\:mm\\:ss} · charge {last.Ceiling} % · {last.MaxTemperature:F1} °C · CPU {last.CpuCycles} calculs · RAM {last.RamPasses} passe(s) {last.RamCheckedMiB} Mio vérifiés · GPU {last.GpuFrames} cycles · erreurs {last.Errors} {last.LastError}\n",
                    token).WaitAsync(TimeSpan.FromSeconds(4), token).ConfigureAwait(false);

                if (jobs.Count > 0 && jobs.All(j => j.IsCompleted) && !token.IsCancellationRequested)
                {
                    finished = true; // toutes les charges sont allées au bout (ex. nombre de passes atteint)
                    break;
                }
                await Task.Delay(1000, token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            Fail(ex.Message);
        }
        finally
        {
            cancel.Cancel();
            events?.Dispose();
            try { await Task.WhenAll(jobs).ConfigureAwait(false); } catch (Exception) { /* erreurs déjà reportées par Fail */ }
        }

        finished |= p.Minutes > 0 && watch.Elapsed.TotalMinutes >= p.Minutes - 0.01;
        var summary = $"{watch.Elapsed:hh\\:mm\\:ss} · {state.Cycles:N0} calculs processeur · {state.CheckedBytes >> 20:N0} Mio de mémoire vérifiés · {state.Frames:N0} cycles graphiques · {state.Errors} erreur(s)"
                      + (string.IsNullOrEmpty(state.LastError) ? "" : $" ({state.LastError})");
        bool nothingRan = (p.Cpu && state.Cycles == 0) || (p.Gpu is not null && state.Frames == 0) || (p.Ram && state.CheckedBytes == 0);
        ActionResult result =
            problem.StartsWith("Arrêt thermique", StringComparison.Ordinal) ? ActionResult.Warning($"{problem} {summary}")
            : problem != "" || state.Errors > 0 ? ActionResult.Failed($"{(problem == "" ? "Erreurs de calcul détectées." : problem)} {summary}")
            : outer.IsCancellationRequested && !finished ? ActionResult.Warning($"Test arrêté avant la fin · {summary}")
            : !finished || nothingRan ? ActionResult.Warning($"Test partiel · {summary}")
            : ActionResult.Ok($"Aucune erreur · {summary}");

        try
        {
            await File.AppendAllTextAsync(trace, $"\n{result.Message}\n", CancellationToken.None).ConfigureAwait(false);
            var final = Path.ChangeExtension(trace, ".txt");
            File.Move(trace, final);
            trace = final;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Write(LogLevel.Warn, "Stabilité", $"Trace non finalisée : {ex.Message}");
        }

        return new StressOutcome(result, last, trace, started, watch.Elapsed,
            count > 0 ? min : null, count > 0 ? sum / count : null, count > 0 ? max : null, ramMiB);
    }
}
