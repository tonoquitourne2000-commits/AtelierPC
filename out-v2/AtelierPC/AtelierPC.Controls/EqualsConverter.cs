using System;
using System.Globalization;
using System.Windows.Data;

namespace AtelierPC.Controls;

public sealed class EqualsConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		return string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.Ordinal);
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (!(value is bool) || !(bool)value)
		{
			return Binding.DoNothing;
		}
		return parameter ?? Binding.DoNothing;
	}
}
