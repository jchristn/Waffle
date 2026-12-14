namespace Waffle.Cli.Tui.Widgets
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using TUIKit;
    using TUIKit.Widgets;
    using Waffle.Reporting;

    /// <summary>
    /// A capacity curve: compliance against a numeric parameter (for example the rule count) as a braille line chart,
    /// with a title line naming the knee and an axis line listing each point. Not thread safe; use it from the UI loop.
    /// </summary>
    public class CapacityCurve : IWidget
    {
        private readonly LineChart _Chart;

        /// <summary>
        /// The curve shown. Never null.
        /// </summary>
        public CurveResult Curve { get; }

        /// <summary>
        /// Instantiate the widget.
        /// </summary>
        /// <param name="curve">Curve. Not null.</param>
        /// <exception cref="ArgumentNullException">Curve is null.</exception>
        public CapacityCurve(CurveResult curve)
        {
            ArgumentNullException.ThrowIfNull(curve);
            Curve = curve;
            List<double> values = curve.Points.OrderBy(p => p.X).Select(p => p.Compliance).ToList();
            if (values.Count == 1) values.Add(values[0]);
            _Chart = new LineChart(values);
            _Chart.Minimum = 0;
            _Chart.Maximum = 1;
            _Chart.Color = Color.FromPalette(6);
        }

        /// <summary>
        /// The title line: parameter, threshold and knee.
        /// </summary>
        /// <returns>Title text.</returns>
        public string TitleText()
        {
            string knee = Curve.Knee == null
                ? "no knee: compliance stays at or above " + TuiText.Score(Curve.Threshold)
                : "knee at " + Curve.Knee.Value.ToString("0.##", CultureInfo.InvariantCulture) + " " + Curve.Parameter + " (below " + TuiText.Score(Curve.Threshold) + ")";
            return "Compliance by " + Curve.Parameter + ": " + knee;
        }

        /// <summary>
        /// The axis line: each point as value=compliance.
        /// </summary>
        /// <returns>Axis text.</returns>
        public string AxisText()
        {
            return String.Join("   ", Curve.Points.OrderBy(p => p.X).Select(p =>
                p.X.ToString("0.##", CultureInfo.InvariantCulture) + ": " + TuiText.Score(p.Compliance) + " (" + p.FullyCompliant + "/" + p.Trials + ")"));
        }

        /// <inheritdoc />
        public Size Measure(Size available)
        {
            return new Size(available.Width, Math.Min(available.Height, 10));
        }

        /// <inheritdoc />
        public void Render(ISurface surface)
        {
            ArgumentNullException.ThrowIfNull(surface);
            int w = surface.Size.Width;
            int h = surface.Size.Height;
            if (w < 1 || h < 1) return;
            surface.DrawText(0, 0, TuiText.Truncate(TitleText(), Math.Max(4, w)), CellStyle.Default);
            if (h >= 3)
            {
                SurfaceView chart = new SurfaceView(surface, new Rect(0, 1, w, h - 2));
                _Chart.Render(chart);
            }
            if (h >= 2) surface.DrawText(0, h - 1, TuiText.Truncate(AxisText(), Math.Max(4, w)), CellStyle.Default);
        }
    }
}
