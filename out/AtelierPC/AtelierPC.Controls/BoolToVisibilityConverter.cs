using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace AtelierPC.Controls;

public sealed class BoolToVisibilityConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		bool flag2;
		if (value is bool flag)
		{
			flag2 = flag;
		}
		else if (value is string value2)
		{
			flag2 = !string.IsNullOrWhiteSpace(value2);
		}
		else
		{
			flag2 = ((value is int num) ? (num != 0) : (value != null));
		}
		bool flag3 = flag2;
		if (parameter is string text && text.Equals("inverse", StringComparison.OrdinalIgnoreCase))
		{
			flag3 = !flag3;
		}
		return (!flag3) ? Visibility.Collapsed : Visibility.Visible;
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException();
	}
}
