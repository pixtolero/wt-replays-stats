using System.Globalization;
using System.Windows;
using System.Windows.Media;
using WtReplayStats.Stats;

namespace WtReplayStats.Controls;

/// <summary>Histogramme simple dessiné sans dépendance externe.</summary>
public class HistogramChart : FrameworkElement
{
    public static readonly DependencyProperty BinsProperty =
        DependencyProperty.Register(nameof(Bins), typeof(List<HistogramBin>), typeof(HistogramChart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public List<HistogramBin>? Bins
    {
        get => (List<HistogramBin>?)GetValue(BinsProperty);
        set => SetValue(BinsProperty, value);
    }

    public static readonly DependencyProperty BarColorProperty =
        DependencyProperty.Register(nameof(BarColor), typeof(Color), typeof(HistogramChart),
            new FrameworkPropertyMetadata(Colors.SteelBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    public Color BarColor
    {
        get => (Color)GetValue(BarColorProperty);
        set => SetValue(BarColorProperty, value);
    }

    /// <summary>Colore les barres selon le signe : vert (négatif) / rouge (positif).</summary>
    public static readonly DependencyProperty ColorBySignProperty =
        DependencyProperty.Register(nameof(ColorBySign), typeof(bool), typeof(HistogramChart),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public bool ColorBySign
    {
        get => (bool)GetValue(ColorBySignProperty);
        set => SetValue(ColorBySignProperty, value);
    }

    private static readonly SolidColorBrush DownTierBrush = Frozen(Color.FromRgb(0x1E, 0x8E, 0x3E));
    private static readonly SolidColorBrush UpTierBrush = Frozen(Color.FromRgb(0xD9, 0x30, 0x25));
    private static readonly SolidColorBrush NeutralBinBrush = Frozen(Color.FromRgb(0x55, 0x55, 0x55));

    private static SolidColorBrush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private SolidColorBrush BarBrushFor(WtReplayStats.Stats.HistogramBin bin, SolidColorBrush defaultBrush)
    {
        if (!ColorBySign)
            return defaultBrush;
        if (bin.Max <= 0.0001)
            return DownTierBrush;
        if (bin.Min >= -0.0001)
            return UpTierBrush;
        return NeutralBinBrush;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var bins = Bins;
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0)
            return;

        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));

        if (bins is null || bins.Count == 0)
        {
            var empty = new FormattedText(Localization.L.T("no_data"), CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, Brushes.Gray,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(empty, new Point(w / 2 - empty.Width / 2, h / 2 - empty.Height / 2));
            return;
        }

        int maxCount = bins.Max(b => b.Count);
        if (maxCount == 0) maxCount = 1;

        const int labelHeight = 18;
        const int valueHeight = 14;
        double plotHeight = h - labelHeight - valueHeight - 4;
        double barW = w / bins.Count;

        var barBrush = new SolidColorBrush(BarColor);
        barBrush.Freeze();
        var emptyBinBrush = new SolidColorBrush(Color.FromRgb(0xEE, 0xEE, 0xEE));
        emptyBinBrush.Freeze();

        var labelTypeface = new Typeface("Segoe UI");
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        for (int i = 0; i < bins.Count; i++)
        {
            var bin = bins[i];
            var rect = new Rect(i * barW + 1, h - labelHeight - 1 - plotHeight * bin.Count / maxCount,
                Math.Max(1, barW - 2), plotHeight * bin.Count / maxCount);
            dc.DrawRectangle(bin.Count > 0 ? BarBrushFor(bin, barBrush) : emptyBinBrush, null, rect);

            if (bin.Count > 0)
            {
                var countText = new FormattedText(bin.Count.ToString(), CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight, labelTypeface, 10, Brushes.DimGray, dpi);
                dc.DrawText(countText, new Point(i * barW + (barW - countText.Width) / 2, rect.Y - valueHeight));
            }

            var labelText = new FormattedText(bin.Label, CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, labelTypeface, 9, Brushes.Gray, dpi);
            double lx = i * barW + (barW - labelText.Width) / 2;
            if (lx < 0) lx = 0;
            if (lx + labelText.Width > w) lx = w - labelText.Width;
            dc.DrawText(labelText, new Point(lx, h - labelHeight));
        }
    }
}
