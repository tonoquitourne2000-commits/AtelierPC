using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Execution;
using AtelierPC.Core.Model;

namespace AtelierPC.ViewModels;

public sealed class TestsViewModel : ObservableObject
{
	private readonly MainViewModel _main;

	public MainViewModel Main => _main;

	public ObservableCollection<ActionCardViewModel> Cards { get; }

	public ObservableCollection<BenchLine> Results { get; } = new ObservableCollection<BenchLine>();

	public ICommand StressCommand { get; }

	public ICommand RunAllCommand { get; }

	public bool HasResults => Results.Count > 0;

	public TestsViewModel(MainViewModel main)
	{
		_main = main;
		Cards = new ObservableCollection<ActionCardViewModel>(main.CardsFor(AppPage.Tests));
		ActionCardViewModel stress = main.Card("charge-carte-graphique");
		StressCommand = new AsyncCommand((object? p) => _main.RunActionAsync(stress, undo: false, new ActionInputs
		{
			DurationMinutes = ((p is string s && int.TryParse(s, out var result)) ? result : 5)
		}), (object? _) => !_main.IsBusy);
		RunAllCommand = new AsyncCommand(RunAllAsync, () => !_main.IsBusy);
		Refresh();
	}

	private async Task RunAllAsync()
	{
		string[] array = new string[4] { "test-processeur", "test-memoire", "test-disque", "test-carte-graphique" };
		foreach (string id in array)
		{
			ActionCardViewModel card = _main.Card(id);
			await _main.RunActionAsync(card, undo: false, null);
			string lastResultKind = card.LastResultKind;
			if ((lastResultKind == "error" || lastResultKind == "none") ? true : false)
			{
				break;
			}
		}
	}

	public void Refresh()
	{
		BenchResults benchResults = new BenchStore(_main.Services.Paths).Load(_main.MachineName);
		CultureInfo cultureInfo = CultureInfo.GetCultureInfo("fr-FR");
		Results.Clear();
		CpuBenchResult cpu = benchResults.Cpu;
		if (cpu != null)
		{
			Results.Add(new BenchLine("Processeur", cpu.SingleThread.ToString("N0", cultureInfo) + " / " + cpu.MultiThread.ToString("N0", cultureInfo) + " pts", $"un cœur / {cpu.Threads} threads · référence ≈ {1000.0:N0} / {7500.0:N0} · {cpu.Date:dd/MM HH:mm}"));
		}
		RamBenchResult ram = benchResults.Ram;
		if (ram != null)
		{
			Results.Add(new BenchLine("Mémoire", ram.CopyGBps.ToString("0.0", cultureInfo) + " Go/s", $"copie · temps d'accès {ram.LatencyNs:0} ns · {ram.Date:dd/MM HH:mm}"));
		}
		DiskBenchResult disk = benchResults.Disk;
		if (disk != null)
		{
			Results.Add(new BenchLine("Disque système", disk.SeqReadMBps.ToString("N0", cultureInfo) + " Mo/s", $"lecture · écriture {disk.SeqWriteMBps.ToString("N0", cultureInfo)} Mo/s · 4 Ko : {disk.Random4kReadIops.ToString("N0", cultureInfo)} IOPS ({disk.Random4kReadIopsQd32.ToString("N0", cultureInfo)} à 32 requêtes) · {disk.Date:dd/MM HH:mm}"));
		}
		GpuBenchResult gpu = benchResults.Gpu;
		if (gpu != null)
		{
			ObservableCollection<BenchLine> results = Results;
			string value = gpu.Gflops.ToString("N0", cultureInfo) + " GFLOPS";
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(3, 3);
			defaultInterpolatedStringHandler.AppendFormatted(gpu.Adapter);
			double? maxTemperatureC = gpu.MaxTemperatureC;
			string value2;
			if (maxTemperatureC.HasValue)
			{
				double valueOrDefault = maxTemperatureC.GetValueOrDefault();
				value2 = $" · {valueOrDefault:0} °C max";
			}
			else
			{
				value2 = "";
			}
			defaultInterpolatedStringHandler.AppendFormatted(value2);
			defaultInterpolatedStringHandler.AppendLiteral(" · ");
			defaultInterpolatedStringHandler.AppendFormatted(gpu.Date, "dd/MM HH:mm");
			results.Add(new BenchLine("Carte graphique", value, defaultInterpolatedStringHandler.ToStringAndClear()));
		}
		OnPropertyChanged("HasResults");
	}
}
