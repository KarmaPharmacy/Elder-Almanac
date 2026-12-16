using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using AccountCataloger.Core.ViewModels;

namespace AccountCataloger.Client.Controls
{
    public sealed class DonutChartControl : FrameworkElement
    {
        public static readonly DependencyProperty SlicesProperty =
            DependencyProperty.Register(
                nameof(Slices),
                typeof(IEnumerable<ChartSlice>),
                typeof(DonutChartControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty CenterTitleProperty =
            DependencyProperty.Register(
                nameof(CenterTitle),
                typeof(string),
                typeof(DonutChartControl),
                new FrameworkPropertyMetadata("0", FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty CenterSubtitleProperty =
            DependencyProperty.Register(
                nameof(CenterSubtitle),
                typeof(string),
                typeof(DonutChartControl),
                new FrameworkPropertyMetadata("STACKS", FrameworkPropertyMetadataOptions.AffectsRender));

        public IEnumerable<ChartSlice>? Slices
        {
            get => (IEnumerable<ChartSlice>?)GetValue(SlicesProperty);
            set => SetValue(SlicesProperty, value);
        }

        public string CenterTitle
        {
            get => (string)GetValue(CenterTitleProperty);
            set => SetValue(CenterTitleProperty, value);
        }

        public string CenterSubtitle
        {
            get => (string)GetValue(CenterSubtitleProperty);
            set => SetValue(CenterSubtitleProperty, value);
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);

            double size = Math.Min(ActualWidth, ActualHeight);
            if (size <= 24)
                return;

            var center = new Point(ActualWidth / 2.0, ActualHeight / 2.0);
            double thickness = Math.Max(14.0, size * 0.16);
            double radius = (size / 2.0) - (thickness / 2.0) - 6.0;
            if (radius <= 8)
                return;

            var trackPen = new Pen(new SolidColorBrush(Color.FromRgb(32, 39, 53)), thickness);
            trackPen.Freeze();
            dc.DrawEllipse(null, trackPen, center, radius, radius);

            var list = Slices?.Where(s => s.Value > 0).ToList() ?? new List<ChartSlice>();
            double total = list.Sum(s => s.Value);
            if (total > 0)
            {
                double currentAngle = -90.0;
                foreach (var slice in list)
                {
                    double sweep = (slice.Value / total) * 360.0;
                    if (sweep >= 359.95)
                    {
                        var fullBrush = ParseBrush(slice.ColorHex);
                        var fullPen = new Pen(fullBrush, thickness);
                        fullPen.Freeze();
                        dc.DrawEllipse(null, fullPen, center, radius, radius);
                        break;
                    }

                    if (sweep > 0.4)
                    {
                        var geom = BuildArcGeometry(center, radius, currentAngle, sweep);
                        var brush = ParseBrush(slice.ColorHex);
                        var pen = new Pen(brush, thickness) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
                        pen.Freeze();
                        dc.DrawGeometry(null, pen, geom);
                    }
                    currentAngle += sweep;
                }
            }

            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var titleText = new FormattedText(
                CenterTitle ?? "0",
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                Math.Max(15, size * 0.13),
                new SolidColorBrush(Color.FromRgb(236, 239, 244)),
                dpi);

            var subText = new FormattedText(
                CenterSubtitle ?? "STACKS",
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                Math.Max(9, size * 0.065),
                new SolidColorBrush(Color.FromRgb(154, 165, 184)),
                dpi);

            double totalH = titleText.Height + subText.Height;
            dc.DrawText(titleText, new Point(center.X - titleText.Width / 2.0, center.Y - totalH / 2.0));
            dc.DrawText(subText, new Point(center.X - subText.Width / 2.0, center.Y - totalH / 2.0 + titleText.Height));
        }

        private static Geometry BuildArcGeometry(Point center, double radius, double startDeg, double sweepDeg)
        {
            double startRad = startDeg * Math.PI / 180.0;
            double endRad = (startDeg + sweepDeg) * Math.PI / 180.0;

            var startPt = new Point(center.X + radius * Math.Cos(startRad), center.Y + radius * Math.Sin(startRad));
            var endPt = new Point(center.X + radius * Math.Cos(endRad), center.Y + radius * Math.Sin(endRad));
            bool isLarge = sweepDeg > 180.0;

            var geom = new StreamGeometry();
            using (var ctx = geom.Open())
            {
                ctx.BeginFigure(startPt, false, false);
                ctx.ArcTo(endPt, new Size(radius, radius), 0, isLarge, SweepDirection.Clockwise, true, false);
            }
            geom.Freeze();
            return geom;
        }

        private static SolidColorBrush ParseBrush(string hex)
        {
            try
            {
                var c = (Color)ColorConverter.ConvertFromString(hex);
                var b = new SolidColorBrush(c);
                b.Freeze();
                return b;
            }
            catch
            {
                return Brushes.Goldenrod;
            }
        }
    }
}
