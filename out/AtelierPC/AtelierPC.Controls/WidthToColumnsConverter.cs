using System;
using System.Globalization;
using System.Windows.Data;

namespace AtelierPC.Controls;

public sealed class WidthToColumnsConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		double num = ((value is double num2) ? num2 : 0.0);
		double num3 = ((parameter is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) && result > 0.0) ? result : 380.0);
		return Math.Clamp((int)(num / num3), 1, 3);
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException();
	}
}
