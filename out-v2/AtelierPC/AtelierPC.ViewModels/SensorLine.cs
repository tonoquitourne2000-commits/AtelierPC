namespace AtelierPC.ViewModels;

public sealed class SensorLine : ObservableObject
{
	private string _value = "—";

	private string _range = string.Empty;

	private string _kind = "text";

	public string Name { get; }

	public string Type { get; }

	public string Value
	{
		get
		{
			return _value;
		}
		set
		{
			Set(ref _value, value, "Value");
		}
	}

	public string Range
	{
		get
		{
			return _range;
		}
		set
		{
			Set(ref _range, value, "Range");
		}
	}

	public string Kind
	{
		get
		{
			return _kind;
		}
		set
		{
			Set(ref _kind, value, "Kind");
		}
	}

	public SensorLine(string name, string type)
	{
		Name = name;
		Type = type;
	}
}
