using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using AtelierPC.Services;
using AtelierPC.ViewModels;

namespace AtelierPC;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        ThemeService.Attach(this);
        _vm = vm;
        DataContext = vm;
        Title = $"AtelierPC - {vm.MachineName}";

        // Défilement automatique du journal vers la dernière ligne.
        vm.LiveLog.CollectionChanged += OnLiveLogChanged;
        Closing += OnClosing;
    }

    private void OnLiveLogChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action != NotifyCollectionChangedAction.Add || LiveLogList.Items.Count == 0) return;
        LiveLogList.ScrollIntoView(LiveLogList.Items[^1]);
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_vm.ConfirmClose()) e.Cancel = true;
    }
}
