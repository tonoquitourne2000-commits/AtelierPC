using System;
using System.Windows;
using System.Windows.Media;

namespace AtelierPC.Controls;

public sealed class ScoreRing : FrameworkElement
{
	public static readonly DependencyProperty ValueProperty = DependencyProperty.Register("Value", typeof(double), typeof(ScoreRing), (PropertyMetadata)(object)new FrameworkPropertyMetadata((object)0.0, FrameworkPropertyMetadataOptions.AffectsRender));

	public static readonly DependencyProperty RingBrushProperty = DependencyProperty.Register("RingBrush", typeof(Brush), typeof(ScoreRing), (PropertyMetadata)(object)new FrameworkPropertyMetadata((object)Brushes.DodgerBlue, FrameworkPropertyMetadataOptions.AffectsRender));

	public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register("TrackBrush", typeof(Brush), typeof(ScoreRing), (PropertyMetadata)(object)new FrameworkPropertyMetadata((object)Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

	public static readonly DependencyProperty RingThicknessProperty = DependencyProperty.Register("RingThickness", typeof(double), typeof(ScoreRing), (PropertyMetadata)(object)new FrameworkPropertyMetadata((object)12.0, FrameworkPropertyMetadataOptions.AffectsRender));

	public double Value
	{
		get
		{
			return (double)((DependencyObject)this).GetValue(ValueProperty);
		}
		set
		{
			((DependencyObject)this).SetValue(ValueProperty, (object)value);
		}
	}

	public Brush RingBrush
	{
		get
		{
			return (Brush)((DependencyObject)this).GetValue(RingBrushProperty);
		}
		set
		{
			((DependencyObject)this).SetValue(RingBrushProperty, (object)value);
		}
	}

	public Brush TrackBrush
	{
		get
		{
			return (Brush)((DependencyObject)this).GetValue(TrackBrushProperty);
		}
		set
		{
			((DependencyObject)this).SetValue(TrackBrushProperty, (object)value);
		}
	}

	public double RingThickness
	{
		get
		{
			return (double)((DependencyObject)this).GetValue(RingThicknessProperty);
		}
		set
		{
			((DependencyObject)this).SetValue(RingThicknessProperty, (object)value);
		}
	}

	protected override void OnRender(DrawingContext dc)
	{
		//IL_005b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0073: Unknown result type (might be due to invalid IL or missing references)
		//IL_0113: Unknown result type (might be due to invalid IL or missing references)
		//IL_013c: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d7: Unknown result type (might be due to invalid IL or missing references)
		//IL_0153: Unknown result type (might be due to invalid IL or missing references)
		//IL_015e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0162: Unknown result type (might be due to invalid IL or missing references)
		double num = Math.Min(ActualWidth, ActualHeight);
		if (num <= RingThickness * 2.0)
		{
			return;
		}
		double num2 = (num - RingThickness) / 2.0;
		Point center = new Point(ActualWidth / 2.0, ActualHeight / 2.0);
		dc.DrawEllipse(null, new Pen(TrackBrush, RingThickness), center, num2, num2);
		double num3 = Math.Clamp(Value, 0.0, 100.0);
		if (num3 <= 0.0)
		{
			return;
		}
		Pen pen = new Pen(RingBrush, RingThickness)
		{
			StartLineCap = PenLineCap.Round,
			EndLineCap = PenLineCap.Round
		};
		if (num3 >= 99.99)
		{
			dc.DrawEllipse(null, pen, center, num2, num2);
			return;
		}
		double num4 = num3 / 100.0 * 2.0 * Math.PI;
		Point startPoint = new Point(center.X, center.Y - num2);
		Point point = new Point(center.X + num2 * Math.Sin(num4), center.Y - num2 * Math.Cos(num4));
		StreamGeometry streamGeometry = new StreamGeometry();
		using (StreamGeometryContext streamGeometryContext = streamGeometry.Open())
		{
			streamGeometryContext.BeginFigure(startPoint, isFilled: false, isClosed: false);
			streamGeometryContext.ArcTo(point, new Size(num2, num2), 0.0, num3 > 50.0, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
		}
		((Freezable)streamGeometry).Freeze();
		dc.DrawGeometry(null, pen, streamGeometry);
	}
}
