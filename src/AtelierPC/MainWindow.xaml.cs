using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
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

    private bool _scrollPending;

    private void OnLiveLogChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action != NotifyCollectionChangedAction.Add || _scrollPending) return;
        _scrollPending = true;
        // Défilement différé : la liste doit d'abord avoir traité l'ajout. Faire défiler pendant la
        // notification provoquait « Un ItemsControl est incohérent par rapport à la source de ses éléments ».
        Dispatcher.InvokeAsync(() =>
        {
            _scrollPending = false;
            int count = LiveLogList.Items.Count;
            if (count == 0 || !LiveLogList.IsVisible) return;
            try { LiveLogList.ScrollIntoView(LiveLogList.Items[count - 1]); }
            catch (InvalidOperationException) { /* défilement seulement : sans conséquence */ }
        }, DispatcherPriority.Background);
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_vm.ConfirmClose()) e.Cancel = true;
    }
}
