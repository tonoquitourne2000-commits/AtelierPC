using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using AtelierPC.Services;
using AtelierPC.ViewModels;
using Microsoft.Win32;

namespace AtelierPC.Views;

public partial class TestsView : UserControl, IComponentConnector
{
	public TestsView()
	{
		InitializeComponent();
		Duration.ItemsSource = new string[12]
		{
			"1", "5", "10", "15", "30", "60", "120", "240", "480", "720",
			"1440", "0"
		};
		Amount.ItemsSource = new string[5] { "25%", "50%", "75%", "90%", "Maximum" };
		Core.ItemsSource = new string[1] { "Tous" }.Concat(from i in Enumerable.Range(0, Math.Min(64, Environment.ProcessorCount))
			select i.ToString());
		Core.SelectedIndex = 0;
		Duration.Text = "1";
		Amount.Text = "25%";
		try
		{
			Adapter.ItemsSource = VerifiedGpu.List();
			Adapter.SelectedIndex = 0;
		}
		catch (Exception ex)
		{
			Adapter.ToolTip = ex.Message;
		}
	}

	private async void Launch(object sender, RoutedEventArgs e)
	{
		try
		{
			if (!(DataContext is TestsViewModel testsViewModel))
			{
				return;
			}
			bool valueOrDefault = Cpu.IsChecked == true;
			bool valueOrDefault2 = Ram.IsChecked == true;
			bool valueOrDefault3 = Video.IsChecked == true;
			bool flag = (Gpu.IsChecked == true) | valueOrDefault3;
			bool flag2 = !int.TryParse(Duration.Text, out var result);
			if (!flag2)
			{
				bool flag3 = ((result < 0 || result > 1440) ? true : false);
				flag2 = flag3;
			}
			int result2 = default;
			bool flag4 = flag2 || !int.TryParse(Passes.Text, out result2);
			if (!flag4)
			{
				bool flag3 = ((result2 < 0 || result2 > 10000) ? true : false);
				flag4 = flag3;
			}
			int result3 = default;
			bool flag5 = flag4 || !int.TryParse(Limit.Text, out result3);
			if (!flag5)
			{
				bool flag3 = ((result3 < 40 || result3 > 90) ? true : false);
				flag5 = flag3;
			}
			if (flag5)
			{
				throw new ArgumentException("Durée 0–1440 min, passes 0–10000, seuil 40–90 °C.");
			}
			int[] array = (from i in Patterns.Children.OfType<CheckBox>().Select((CheckBox c, int i) => (c.IsChecked != true) ? (-1) : i)
				where i >= 0
				select i).ToArray();
			if (valueOrDefault2 && array.Length == 0)
			{
				throw new ArgumentException("Choisir un motif.");
			}
			AdapterChoice adapterChoice = (flag ? (Adapter.SelectedItem as AdapterChoice) : null);
			if (flag && adapterChoice == null)
			{
				throw new ArgumentException("GPU non disponible.");
			}
			string text = null;
			if (Disk.IsChecked == true)
			{
				OpenFileDialog openFileDialog = new OpenFileDialog
				{
					Title = "Fichier existant à lire en boucle, sans écriture"
				};
				if (openFileDialog.ShowDialog() != true)
				{
					return;
				}
				text = openFileDialog.FileName;
			}
			if (!valueOrDefault && !valueOrDefault2 && !flag && text == null)
			{
				throw new ArgumentException("Choisir un composant.");
			}
			await testsViewModel.Main.Stress(new StressPlan(valueOrDefault, valueOrDefault2, adapterChoice, valueOrDefault3, result, (int)LoadSlider.Value, Core.SelectedIndex - 1, Amount.Text, result2, array, StopFirst.IsChecked == true, result3, text));
		}
		catch (Exception ex)
		{
			MessageBox.Show(ex.Message, "Stabilité");
		}
	}

	private void Preset(object sender, RoutedEventArgs e)
	{
		Duration.Text = (string)((Button)sender).Tag;
	}

	private void MemoryTool(object sender, RoutedEventArgs e)
	{
		try
		{
			Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "mdsched.exe"))
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			MessageBox.Show(ex.Message);
		}
	}
}
