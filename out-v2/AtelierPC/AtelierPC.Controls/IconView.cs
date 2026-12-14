using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AtelierPC.Controls;

public sealed class IconView : Control
{
	public static readonly DependencyProperty DataProperty = DependencyProperty.Register("Data", typeof(Geometry), typeof(IconView), (PropertyMetadata)(object)new FrameworkPropertyMetadata((object)null, FrameworkPropertyMetadataOptions.AffectsRender));

	public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register("StrokeThickness", typeof(double), typeof(IconView), (PropertyMetadata)(object)new FrameworkPropertyMetadata((object)1.8, FrameworkPropertyMetadataOptions.AffectsRender));

	public Geometry? Data
	{
		get
		{
			return (Geometry)((DependencyObject)this).GetValue(DataProperty);
		}
		set
		{
			((DependencyObject)this).SetValue(DataProperty, (object)value);
		}
	}

	public double StrokeThickness
	{
		get
		{
			return (double)((DependencyObject)this).GetValue(StrokeThicknessProperty);
		}
		set
		{
			((DependencyObject)this).SetValue(StrokeThicknessProperty, (object)value);
		}
	}
}
