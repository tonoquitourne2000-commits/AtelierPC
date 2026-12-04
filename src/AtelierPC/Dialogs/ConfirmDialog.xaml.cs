using System.Windows;
using System.Windows.Media;
using AtelierPC.Services;

namespace AtelierPC.Dialogs;

public enum DialogKind { Info, Warning, Danger, Success, Error }

/// <summary>Fenêtre de confirmation ou d'information aux couleurs de l'application.</summary>
public partial class ConfirmDialog : Window
{
    public ConfirmDialog(string title, string message, string confirmText, string? cancelText, DialogKind kind)
    {
        InitializeComponent();
        ThemeService.Attach(this);
        TitleText.Text = title;
        MessageText.Text = message;
        ConfirmButton.Content = confirmText;
        if (cancelText is null) CancelButton.Visibility = Visibility.Collapsed;
        else CancelButton.Content = cancelText;

        (string bg, string fg, string icon) = kind switch
        {
            DialogKind.Warning or DialogKind.Danger => ("Badge.Sens.Bg", "Badge.Sens.Fg", "Icon.Warning"),
            DialogKind.Success => ("Badge.Safe.Bg", "Badge.Safe.Fg", "Icon.Check"),
            DialogKind.Error => ("Status.Error.Bg", "Status.Error", "Icon.Warning"),
            _ => ("Badge.Mod.Bg", "Badge.Mod.Fg", "Icon.Info"),
        };
        IconBg.SetResourceReference(BackgroundProperty, bg);
        IconGlyph.SetResourceReference(ForegroundProperty, fg);
        IconGlyph.Data = (Geometry)FindResource(icon);
        if (kind == DialogKind.Danger) ConfirmButton.Style = (Style)FindResource("Btn.Lab");

        // Action risquée : le bouton par défaut (Entrée) est « Annuler ».
        if (kind is DialogKind.Danger && cancelText is not null)
        {
            ConfirmButton.IsDefault = false;
            CancelButton.IsDefault = true;
        }
    }

    private void OnConfirm(object sender, RoutedEventArgs e) => DialogResult = true;
}

/// <summary>Raccourcis pour afficher les boîtes de dialogue.</summary>
public static class DialogService
{
    public static Window? Owner => Application.Current?.MainWindow is { IsLoaded: true } w ? w : null;

    public static bool Confirm(string title, string message, string confirmText = "Continuer", DialogKind kind = DialogKind.Warning)
    {
        var d = new ConfirmDialog(title, message, confirmText, "Annuler", kind) { Owner = Owner };
        if (d.Owner is null) d.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return d.ShowDialog() == true;
    }

    public static void Inform(string title, string message, DialogKind kind = DialogKind.Info)
    {
        var d = new ConfirmDialog(title, message, "OK", null, kind) { Owner = Owner };
        if (d.Owner is null) d.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        d.ShowDialog();
    }

    public static T Show<T>(T dialog) where T : Window
    {
        dialog.Owner = Owner;
        if (dialog.Owner is null) dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return dialog;
    }
}
