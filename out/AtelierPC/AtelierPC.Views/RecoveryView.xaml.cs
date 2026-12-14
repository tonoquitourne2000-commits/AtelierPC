using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using AtelierPC.ViewModels;

namespace AtelierPC.Views;

public partial class RecoveryView : UserControl, IComponentConnector
{
	private readonly DispatcherTimer watchTimer = new DispatcherTimer
	{
		Interval = TimeSpan.FromMinutes(15L)
	};

	public RecoveryView()
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Expected Obj, but got Unknown
		InitializeComponent();
		watchTimer.Tick += (object? _, EventArgs _) =>
		{
			if (IsVisible && DataContext is RecoveryViewModel recoveryViewModel && recoveryViewModel.SmartCard.RunCommand.CanExecute(null))
			{
				recoveryViewModel.SmartCard.RunCommand.Execute(null);
			}
		};
		Unloaded += (object _, RoutedEventArgs _) =>
		{
			watchTimer.Stop();
			Watch.IsChecked = false;
		};
	}

	private void Schedule(object sender, RoutedEventArgs e)
	{
		watchTimer.IsEnabled = ((CheckBox)sender).IsChecked == true;
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "10.0.0.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
