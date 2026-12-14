using System.Collections.ObjectModel;

namespace AtelierPC.ViewModels;

public sealed class SensorGroup
{
	public string Title { get; }

	public string Kind { get; }

	public string KindLabel => Kind switch
	{
		"cpu" => "Processeur", 
		"gpu" => "Carte graphique", 
		"ram" => "Mémoire", 
		"battery" => "Batterie", 
		_ => "Carte mère", 
	};

	public ObservableCollection<SensorSection> Sections { get; } = new ObservableCollection<SensorSection>();

	public SensorGroup(string title, string kind)
	{
		Title = title;
		Kind = kind;
	}
}
