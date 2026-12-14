using AtelierPC.Core.Config;

namespace AtelierPC.ViewModels;

public sealed class SoftwareChoice : ObservableObject
{
	private bool _isSelected;

	public SoftwareItem Item { get; }

	public string Name => Item.Name;

	public string WingetId => Item.WingetId;

	public bool IsSelected
	{
		get
		{
			return _isSelected;
		}
		set
		{
			Set(ref _isSelected, value, "IsSelected");
		}
	}

	public SoftwareChoice(SoftwareItem item)
	{
		Item = item;
		_isSelected = item.Default;
	}
}
