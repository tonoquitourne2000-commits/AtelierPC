using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using AtelierPC.Core.Bench;
using AtelierPC.Core.Diagnostics;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;

namespace AtelierPC.Services;

public sealed class SensorService : IDisposable
{
	private readonly object _lock = new object();

	private Computer? _computer;

	private Task<bool>? _opening;

	private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

	public string? Error { get; private set; }

	public double? CpuTemperature { get; private set; }

	public double? GpuTemperature { get; private set; }

	public DateTime? LastRead { get; private set; }

	public static bool PawnIoInstalled
	{
		get
		{
			try
			{
				using RegistryKey registryKey = Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Services\\PawnIO");
				return registryKey != null;
			}
			catch (Exception)
			{
				return false;
			}
		}
	}

	public Task<bool> EnsureOpenAsync()
	{
		lock (_lock)
		{
			return _opening ?? (_opening = Task.Run(() =>
			{
				try
				{
					Computer computer = new Computer
					{
						IsCpuEnabled = true,
						IsGpuEnabled = true,
						IsMemoryEnabled = true,
						IsMotherboardEnabled = true,
						IsBatteryEnabled = true,
						IsStorageEnabled = false,
						IsNetworkEnabled = false,
						IsControllerEnabled = false
					};
					computer.Open();
					lock (_lock)
					{
						_computer = computer;
					}
					return true;
				}
				catch (Exception ex)
				{
					Error = "Lecture des capteurs impossible : " + ex.Message;
					return false;
				}
			}));
		}
	}

	public void Reset()
	{
		lock (_lock)
		{
			try
			{
				_computer?.Close();
			}
			catch (Exception)
			{
			}
			_computer = null;
			_opening = null;
			Error = null;
		}
	}

	public IReadOnlyList<SensorSample> Read()
	{
		List<SensorSample> list = new List<SensorSample>();
		lock (_lock)
		{
			if (_computer == null)
			{
				return list;
			}
			foreach (IHardware item in _computer.Hardware)
			{
				try
				{
					item.Update();
					Collect(item, item, list);
					IHardware[] subHardware = item.SubHardware;
					foreach (IHardware hardware in subHardware)
					{
						hardware.Update();
						Collect(item, hardware, list);
					}
				}
				catch (Exception)
				{
				}
			}
		}
		CpuTemperature = MaxOf(list, "cpu");
		GpuTemperature = MaxOf(list, "gpu", "GPU Core");
		LastRead = DateTime.Now;
		return list;
	}

	private static double? MaxOf(List<SensorSample> list, string kind, string? preferName = null)
	{
		List<SensorSample> list2 = list.Where((SensorSample s) =>
		{
			if (s.HardwareKind == kind && s.Type == "Temperature" && ThermalGuard.Absolute(s.Name))
			{
				float? value = s.Value;
				if (value.HasValue)
				{
					float valueOrDefault = value.GetValueOrDefault();
					if (valueOrDefault > 0f)
					{
						return valueOrDefault < 150f;
					}
				}
				return false;
			}
			return false;
		}).ToList();
		if (list2.Count == 0)
		{
			return null;
		}
		if (preferName != null)
		{
			SensorSample sensorSample = list2.FirstOrDefault((SensorSample t) => t.Name.Equals(SensorNames.French(preferName), StringComparison.OrdinalIgnoreCase));
			if ((object)sensorSample != null)
			{
				return sensorSample.Value;
			}
		}
		return list2.FirstOrDefault((SensorSample t) => t.Name.Contains("boîtier", StringComparison.OrdinalIgnoreCase) || t.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase))?.Value ?? list2.Max((SensorSample t) => t.Value);
	}

	private static void Collect(IHardware root, IHardware hw, List<SensorSample> list)
	{
		string hardwareKind = KindOf(root.HardwareType);
		ISensor[] sensors = hw.Sensors;
		foreach (ISensor sensor in sensors)
		{
			string text = sensor.SensorType.ToString();
			bool flag;
			switch (text)
			{
			case "Data":
			case "Load":
			case "Clock":
			case "Level":
			case "Power":
			case "Control":
			case "Voltage":
			case "Temperature":
			case "Fan":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				list.Add(new SensorSample(sensor.Identifier.ToString(), root.Name, hardwareKind, SensorNames.French(sensor.Name), text, sensor.Value, sensor.Min, sensor.Max));
			}
		}
	}

	public static string KindOf(HardwareType t)
	{
		switch (t)
		{
		case HardwareType.Cpu:
			return "cpu";
		case HardwareType.GpuNvidia:
		case HardwareType.GpuAmd:
		case HardwareType.GpuIntel:
			return "gpu";
		case HardwareType.Memory:
			return "ram";
		case HardwareType.Battery:
			return "battery";
		default:
			return "board";
		}
	}

	public static string Format(string type, float? v)
	{
		if (v.HasValue)
		{
			float valueOrDefault = v.GetValueOrDefault();
			string result;
			switch (type)
			{
			case "Temperature":
				result = valueOrDefault.ToString("0", Fr) + " °C";
				break;
			case "Load":
			case "Control":
			case "Level":
				result = valueOrDefault.ToString("0", Fr) + " %";
				break;
			case "Clock":
				result = ((valueOrDefault >= 1000f) ? ((valueOrDefault / 1000f).ToString("0.00", Fr) + " GHz") : (valueOrDefault.ToString("0", Fr) + " MHz"));
				break;
			case "Fan":
				result = valueOrDefault.ToString("0", Fr) + " tr/min";
				break;
			case "Power":
				result = valueOrDefault.ToString("0.0", Fr) + " W";
				break;
			case "Voltage":
				result = valueOrDefault.ToString("0.000", Fr) + " V";
				break;
			case "Data":
				result = valueOrDefault.ToString("0.0", Fr) + " Go";
				break;
			default:
				result = valueOrDefault.ToString("0.##", Fr);
				break;
			}
			return result;
		}
		return "—";
	}

	public static string TypeLabel(string type)
	{
		return type switch
		{
			"Temperature" => "Températures", 
			"Load" => "Charges", 
			"Clock" => "Fréquences", 
			"Fan" => "Ventilateurs", 
			"Power" => "Puissances", 
			"Voltage" => "Tensions", 
			"Data" => "Mémoire", 
			"Level" => "Niveaux", 
			"Control" => "Commandes de ventilation", 
			_ => type, 
		};
	}

	public void Dispose()
	{
		lock (_lock)
		{
			try
			{
				_computer?.Close();
			}
			catch (Exception)
			{
			}
			_computer = null;
		}
	}
}
