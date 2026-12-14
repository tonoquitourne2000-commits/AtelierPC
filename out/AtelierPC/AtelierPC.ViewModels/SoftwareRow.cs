namespace AtelierPC.ViewModels;

public sealed class SoftwareRow : ObservableObject
{
	private string _name;

	private string _wingetId;

	private bool _default;

	public string Name
	{
		get
		{
			return _name;
		}
		set
		{
			Set(ref _name, value, "Name");
		}
	}

	public string WingetId
	{
		get
		{
			return _wingetId;
		}
		set
		{
			Set(ref _wingetId, value, "WingetId");
		}
	}

	public bool Default
	{
		get
		{
			return _default;
		}
		set
		{
			Set(ref _default, value, "Default");
		}
	}

	public SoftwareRow(string name, string id, bool isDefault)
	{
		_name = name;
		_wingetId = id;
		_default = isDefault;
	}
}
