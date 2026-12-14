using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using AtelierPC.ViewModels;

namespace AtelierPC.Views;

public partial class ActionsPageView : UserControl, IComponentConnector, IStyleConnector
{
	public ActionsPageView()
	{
		InitializeComponent();
	}

	private void Change(object sender, RoutedEventArgs e)
	{
		if (DataContext is ActionsPageViewModel actionsPageViewModel && sender is Button button)
		{
			actionsPageViewModel.ChangeIcons(button.DataContext as DesktopRow, button.Tag as string != "hide");
		}
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "10.0.0.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
