using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace AtelierPC.Controls;

/// <summary>Vrai → Visible, faux/null → Collapsed. Paramètre « inverse » pour l'inverse.</summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool v = value switch
        {
            bool b => b,
            string s => !string.IsNullOrWhiteSpace(s),
            int i => i != 0,
            null => false,
            _ => true,
        };
        if (parameter is string p && p.Equals("inverse", StringComparison.OrdinalIgnoreCase)) v = !v;
        return v ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>
/// Pour les boutons radio de navigation : vrai quand la valeur liée est égale au paramètre ;
/// en retour, coché → paramètre.
/// </summary>
public sealed class EqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.Ordinal);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? parameter ?? Binding.DoNothing : Binding.DoNothing;
}

/// <summary>
/// Largeur disponible → nombre de colonnes (1 à 3). Le paramètre est la largeur
/// minimale d'une carte en pixels (380 par défaut).
/// </summary>
public sealed class WidthToColumnsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        double w = value is double d ? d : 0;
        double min = parameter is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var m) && m > 0 ? m : 380;
        return Math.Clamp((int)(w / min), 1, 3);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Libellé court de l'état d'un logiciel du catalogue.</summary>
public sealed class PackageStateConverter : IValueConverter
{
    public static readonly PackageStateConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is ViewModels.PackageState s ? ViewModels.CatalogueItem.Label(s) : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
