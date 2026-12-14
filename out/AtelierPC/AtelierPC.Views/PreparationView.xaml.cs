using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using AtelierPC.ViewModels;

namespace AtelierPC.Views;

public partial class PreparationView : UserControl, IComponentConnector, IStyleConnector
{
	public PreparationView()
	{
		InitializeComponent();
	}

	private async void InstallOne(object sender, RoutedEventArgs e)
	{
		if (DataContext is PreparationViewModel preparationViewModel && sender is Button { DataContext: SoftwareChoice dataContext })
		{
			await preparationViewModel.InstallOne(dataContext);
		}
	}

	private void SelectAll(object sender, RoutedEventArgs e)
	{
		if (!(DataContext is PreparationViewModel preparationViewModel))
		{
			return;
		}
		foreach (SoftwareChoice item in preparationViewModel.Software)
		{
			item.IsSelected = ((Button)sender).Tag as string == "all";
		}
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "10.0.0.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
