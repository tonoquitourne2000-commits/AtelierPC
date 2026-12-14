using System.Collections.ObjectModel;

namespace AtelierPC.ViewModels;

public sealed class SensorSection
{
	public string Title { get; }

	public ObservableCollection<SensorLine> Lines { get; } = new ObservableCollection<SensorLine>();

	public SensorSection(string title)
	{
		Title = title;
	}
}
