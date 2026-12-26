namespace Waffle.Cli.Tui
{
    using System;
    using System.Globalization;
    using System.Text;

    /// <summary>
    /// Formatting helpers shared by the TUI screens. Output never contains em dashes. Thread safe (stateless).
    /// </summary>
    public static class TuiText
    {
        /// <summary>
        /// Waffle's version, for example "v0.1.0".
        /// </summary>
        public static string Version
        {
            get
            {
                string v = WaffleCli.VersionText();
                if (v.StartsWith("waffle ", StringComparison.Ordinal)) v = v.Substring(7);
                int plus = v.IndexOf('+');
                if (plus > 0) v = v.Substring(0, plus);
                return "v" + v;
            }
        }

        /// <summary>
        /// A path relative to a base folder when it is inside it, otherwise the path itself.
        /// </summary>
        /// <param name="path">Path.</param>
        /// <param name="baseDirectory">Base folder.</param>
        /// <returns>For example "./results".</returns>
        public static string ShortPath(string? path, string baseDirectory)
        {
            CliGuard.NotNull(baseDirectory, nameof(baseDirectory));
            if (String.IsNullOrEmpty(path)) return "";
            try
            {
                string rel = System.IO.Path.GetRelativePath(baseDirectory, path);
                if (!rel.StartsWith("..", StringComparison.Ordinal) && !System.IO.Path.IsPathRooted(rel)) return rel == "." ? "." : "." + System.IO.Path.DirectorySeparatorChar + rel;
            }
            catch (ArgumentException)
            {
                return path;
            }
            return path;
        }

        /// <summary>
        /// Text shown for a missing value.
        /// </summary>
        public static string Missing
        {
            get { return "n/a"; }
        }

        /// <summary>
        /// Format a score from 0 to 1 with two decimals.
        /// </summary>
        /// <param name="score">Score or null.</param>
        /// <returns>For example 0.72, or n/a.</returns>
        public static string Score(double? score)
        {
            if (score == null || Double.IsNaN(score.Value)) return Missing;
            return score.Value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Format a signed delta with two decimals.
        /// </summary>
        /// <param name="delta">Delta or null.</param>
        /// <returns>For example +0.04, or n/a.</returns>
        public static string Delta(double? delta)
        {
            if (delta == null || Double.IsNaN(delta.Value)) return Missing;
            return (delta.Value >= 0 ? "+" : "") + delta.Value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Format a 95% interval.
        /// </summary>
        /// <param name="low">Lower bound.</param>
        /// <param name="high">Upper bound.</param>
        /// <returns>For example [0.64, 0.79], or n/a.</returns>
        public static string Interval(double? low, double? high)
        {
            if (low == null || high == null) return Missing;
            return "[" + Score(low) + ", " + Score(high) + "]";
        }

        /// <summary>
        /// Draw a horizontal bar of block characters.
        /// </summary>
        /// <param name="value">Fraction from 0 to 1, or null for an empty track.</param>
        /// <param name="width">Width in cells, at least 1.</param>
        /// <returns>Bar text exactly width cells wide.</returns>
        public static string Bar(double? value, int width)
        {
            if (width < 1) width = 1;
            int filled = 0;
            if (value != null && !Double.IsNaN(value.Value))
            {
                double v = Math.Max(0, Math.Min(1, value.Value));
                filled = (int)Math.Round(v * width, MidpointRounding.AwayFromZero);
            }
            StringBuilder sb = new StringBuilder();
            sb.Append('█', filled);
            sb.Append('░', width - filled);
            return sb.ToString();
        }

        /// <summary>
        /// Shorten text to a maximum length, ending with "..." when cut, and flatten line breaks.
        /// </summary>
        /// <param name="text">Text or null.</param>
        /// <param name="max">Maximum length, at least 4.</param>
        /// <returns>Shortened text.</returns>
        public static string Truncate(string? text, int max)
        {
            if (String.IsNullOrEmpty(text)) return "";
            if (max < 4) max = 4;
            string flat = text.Replace("\r", " ").Replace("\n", " ");
            if (flat.Length <= max) return flat;
            return flat.Substring(0, max - 3) + "...";
        }

        /// <summary>
        /// Replace em dashes with a plain hyphen sequence so nothing the TUI prints contains one.
        /// </summary>
        /// <param name="text">Text or null.</param>
        /// <returns>Text without U+2014.</returns>
        public static string Plain(string? text)
        {
            if (String.IsNullOrEmpty(text)) return "";
            return text.Replace("\u2014", " - ");
        }

        /// <summary>
        /// Format a UTC time for lists.
        /// </summary>
        /// <param name="utc">Time. Any value is valid.</param>
        /// <returns>yyyy-MM-dd HH:mm.</returns>
        public static string Date(DateTime utc)
        {
            return utc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Format a count.
        /// </summary>
        /// <param name="value">Value. Any value is valid.</param>
        /// <returns>Invariant number with thousands separators.</returns>
        public static string Count(long value)
        {
            return value.ToString("#,0", CultureInfo.InvariantCulture);
        }
    }
}
