using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace WtReplayStats.Controls;

/// <summary>Une série temporelle simple (valeurs ordonnées, X implicite = index).</summary>
public sealed class TimeSeries
{
    public string Label { get; init; } = "";
    public Color Color { get; init; }
    public List<double> Values { get; init; } = new();
}

/// <summary>Courbe(s) temporelle(s) dessinée(s) sans dépendance externe.</summary>
public class TimeSeriesChart : FrameworkElement
{
    public static readonly DependencyProperty SeriesProperty =
        DependencyProperty.Register(nameof(Series), typeof(List<TimeSeries>), typeof(TimeSeriesChart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public List<TimeSeries>? Series
    {
        get => (List<TimeSeries>?)GetValue(SeriesProperty);
        set => SetValue(SeriesProperty, value);
    }

    public static readonly DependencyProperty LeftLabelProperty =
        DependencyProperty.Register(nameof(LeftLabel), typeof(string), typeof(TimeSeriesChart),
            new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public string LeftLabel
    {
        get => (string)GetValue(LeftLabelProperty);
        set => SetValue(LeftLabelProperty, value);
    }

    public static readonly DependencyProperty RightLabelProperty =
        DependencyProperty.Register(nameof(RightLabel), typeof(string), typeof(TimeSeriesChart),
            new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public string RightLabel
    {
        get => (string)GetValue(RightLabelProperty);
        set => SetValue(RightLabelProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0)
            return;

        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var typeface = new Typeface("Segoe UI");

        var series = Series?.Where(s => s.Values.Count > 0).ToList();
        if (series is null || series.Count == 0)
        {
            var empty = new FormattedText(Localization.L.T("no_data"), CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, typeface, 12, Brushes.Gray, dpi);
            dc.DrawText(empty, new Point(w / 2 - empty.Width / 2, h / 2 - empty.Height / 2));
            return;
        }

        const double padLeft = 40, padRight = 10, padTop = 8, padBottom = 20;
        double plotW = Math.Max(1, w - padLeft - padRight);
        double plotH = Math.Max(1, h - padTop - padBottom);

        double maxY = Math.Max(1, series.Max(s => s.Values.Max()));

        var axisBrush = new SolidColorBrush(Color.FromRgb(0xCC, 0xCC, 0xCC));
        axisBrush.Freeze();
        dc.DrawLine(new Pen(axisBrush, 1), new Point(padLeft, h - padBottom),
            new Point(w - padRight, h - padBottom));
        dc.DrawLine(new Pen(axisBrush, 1), new Point(padLeft, padTop), new Point(padLeft, h - padBottom));

        FormattedText Text(string s, double size, Brush brush) =>
            new(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, size, brush, dpi);

        var yMaxText = Text(maxY.ToString("0"), 9, Brushes.Gray);
        dc.DrawText(yMaxText, new Point(padLeft - yMaxText.Width - 3, padTop - 2));
        var zeroText = Text("0", 9, Brushes.Gray);
        dc.DrawText(zeroText, new Point(padLeft - zeroText.Width - 3, h - padBottom - zeroText.Height + 2));

        foreach (var s in series)
        {
            var pen = new Pen(new SolidColorBrush(s.Color), 2);
            pen.Freeze();

            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                double x0 = padLeft;
                double y0 = padTop + plotH - plotH * s.Values[0] / maxY;
                ctx.BeginFigure(new Point(x0, y0), false, false);
                for (int i = 1; i < s.Values.Count; i++)
                {
                    double x = s.Values.Count == 1 ? padLeft : padLeft + plotW * i / (s.Values.Count - 1);
                    double y = padTop + plotH - plotH * s.Values[i] / maxY;
                    ctx.LineTo(new Point(x, y), true, false);
                }
            }
            geo.Freeze();
            dc.DrawGeometry(null, pen, geo);
        }

        var legendX = w - padRight;
        foreach (var s in series.AsEnumerable().Reverse())
        {
            var label = Text(s.Label, 10, new SolidColorBrush(s.Color) { Opacity = 1 });
            legendX -= label.Width + 12;
            dc.DrawText(label, new Point(legendX + 12, padTop));
            var swatch = new SolidColorBrush(s.Color);
            swatch.Freeze();
            dc.DrawRectangle(swatch, null, new Rect(legendX, padTop + 2, 8, 8));
        }

        if (!string.IsNullOrEmpty(LeftLabel))
            dc.DrawText(Text(LeftLabel, 9, Brushes.Gray), new Point(padLeft, h - padBottom + 4));
        if (!string.IsNullOrEmpty(RightLabel))
        {
            var right = Text(RightLabel, 9, Brushes.Gray);
            dc.DrawText(right, new Point(Math.Max(padLeft, w - padRight - right.Width), h - padBottom + 4));
        }
    }
}
