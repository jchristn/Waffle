namespace Waffle.Cli.Tui.Widgets
{
    using System;
    using TUIKit;
    using TUIKit.Widgets;

    /// <summary>
    /// A compliance bar: a block bar for the score followed by the score and its 95% interval, colored green at or
    /// above the strong threshold, red at or below the weak threshold and yellow between. Not thread safe; use it from
    /// the UI loop.
    /// </summary>
    public class ComplianceBar : IWidget
    {
        private int _BarWidth = 20;
        private double? _Score = null;
        private double? _Low = null;
        private double? _High = null;
        private double _StrongThreshold = 0.9;
        private double _WeakThreshold = 0.6;

        /// <summary>
        /// Score from 0 to 1, or null when nothing was graded.
        /// Clamped to 0 to 1; not a number counts as null.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = CliGuard.Fraction(value); }
        }

        /// <summary>
        /// Lower bound of the interval, or null.
        /// Clamped to 0 to 1; not a number counts as null.
        /// </summary>
        public double? Low
        {
            get { return _Low; }
            set { _Low = CliGuard.Fraction(value); }
        }

        /// <summary>
        /// Upper bound of the interval, or null.
        /// Clamped to 0 to 1; not a number counts as null.
        /// </summary>
        public double? High
        {
            get { return _High; }
            set { _High = CliGuard.Fraction(value); }
        }

        /// <summary>
        /// Width of the bar part in cells. Default 20, minimum 1, maximum 200.
        /// </summary>
        public int BarWidth
        {
            get { return _BarWidth; }
            set
            {
                if (value < 1 || value > 200) throw new ArgumentOutOfRangeException(nameof(BarWidth), "Bar width must be between 1 and 200.");
                _BarWidth = value;
            }
        }

        /// <summary>
        /// Scores at or above this are drawn green. Default 0.9.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double StrongThreshold
        {
            get { return _StrongThreshold; }
            set { _StrongThreshold = CliGuard.Range(value, 0, 1); }
        }

        /// <summary>
        /// Scores at or below this are drawn red. Default 0.6.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double WeakThreshold
        {
            get { return _WeakThreshold; }
            set { _WeakThreshold = CliGuard.Range(value, 0, 1); }
        }

        /// <summary>
        /// Instantiate an empty bar.
        /// </summary>
        public ComplianceBar()
        {
        }

        /// <summary>
        /// Instantiate a bar for a score and interval.
        /// </summary>
        /// <param name="score">Score or null.</param>
        /// <param name="low">Lower bound or null.</param>
        /// <param name="high">Upper bound or null.</param>
        public ComplianceBar(double? score, double? low, double? high)
        {
            Score = CliGuard.Fraction(score);
            Low = CliGuard.Fraction(low);
            High = CliGuard.Fraction(high);
        }

        /// <summary>
        /// Build the bar as styled text.
        /// </summary>
        /// <param name="score">Score or null.</param>
        /// <param name="low">Lower bound or null.</param>
        /// <param name="high">Upper bound or null.</param>
        /// <param name="barWidth">Bar width in cells.</param>
        /// <param name="strong">Strong threshold.</param>
        /// <param name="weak">Weak threshold.</param>
        /// <returns>Styled text.</returns>
        public static StyledText ToStyledText(double? score, double? low, double? high, int barWidth, double strong, double weak)
        {
            CliGuard.Range(strong, 0, 1, nameof(strong));
            CliGuard.Range(weak, 0, 1, nameof(weak));
            StyledText bar = Text.From(TuiText.Bar(score, Math.Clamp(barWidth, 0, 1000)));
            if (score != null)
            {
                if (score.Value >= strong) bar = bar.Green();
                else if (score.Value <= weak) bar = bar.Red();
                else bar = bar.Yellow();
            }
            else
            {
                bar = bar.Dim();
            }
            string tail = " " + TuiText.Score(score);
            if (low != null && high != null) tail += " " + TuiText.Interval(low, high);
            return bar.Append(tail);
        }

        /// <inheritdoc />
        public Size Measure(Size available)
        {
            StyledText text = ToStyledText(Score, Low, High, _BarWidth, StrongThreshold, WeakThreshold);
            return new Size(Math.Min(available.Width, text.Width), Math.Min(available.Height, 1));
        }

        /// <inheritdoc />
        public void Render(ISurface surface)
        {
            ArgumentNullException.ThrowIfNull(surface);
            if (surface.Size.Height < 1 || surface.Size.Width < 1) return;
            surface.DrawStyledText(0, 0, ToStyledText(Score, Low, High, _BarWidth, StrongThreshold, WeakThreshold));
        }
    }
}
