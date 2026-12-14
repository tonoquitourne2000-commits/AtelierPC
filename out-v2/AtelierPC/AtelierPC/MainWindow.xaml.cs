using System;
using System.CodeDom.Compiler;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using AtelierPC.Services;
using AtelierPC.ViewModels;

namespace AtelierPC;

public partial class MainWindow : Window, IComponentConnector
{
	private readonly MainViewModel _vm;

	private bool _scrollPending;

	public MainWindow(MainViewModel vm)
	{
		InitializeComponent();
		ThemeService.Attach(this);
		_vm = vm;
		DataContext = vm;
		Title = "AtelierPC - " + vm.MachineName;
		vm.LiveLog.CollectionChanged += OnLiveLogChanged;
		Closing += OnClosing;
	}

	private void OnLiveLogChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		if (e.Action != NotifyCollectionChangedAction.Add || _scrollPending)
		{
			return;
		}
		_scrollPending = true;
		((DispatcherObject)this).Dispatcher.InvokeAsync((Action)(() =>
		{
			_scrollPending = false;
			int count = LiveLogList.Items.Count;
			if (count == 0 || !LiveLogList.IsVisible)
			{
				return;
			}
			try
			{
				LiveLogList.ScrollIntoView(LiveLogList.Items[count - 1]);
			}
			catch (InvalidOperationException)
			{
			}
		}), (DispatcherPriority)4);
	}

	private void OnClosing(object? sender, CancelEventArgs e)
	{
		if (!_vm.ConfirmClose())
		{
			e.Cancel = true;
		}
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "10.0.16.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
