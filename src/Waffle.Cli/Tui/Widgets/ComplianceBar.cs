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

        /// <summary>
        /// Score from 0 to 1, or null when nothing was graded.
        /// </summary>
        public double? Score { get; set; } = null;

        /// <summary>
        /// Lower bound of the interval, or null.
        /// </summary>
        public double? Low { get; set; } = null;

        /// <summary>
        /// Upper bound of the interval, or null.
        /// </summary>
        public double? High { get; set; } = null;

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
        /// </summary>
        public double StrongThreshold { get; set; } = 0.9;

        /// <summary>
        /// Scores at or below this are drawn red. Default 0.6.
        /// </summary>
        public double WeakThreshold { get; set; } = 0.6;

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
            Score = score;
            Low = low;
            High = high;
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
            StyledText bar = Text.From(TuiText.Bar(score, barWidth));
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
