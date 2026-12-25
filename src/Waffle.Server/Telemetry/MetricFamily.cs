namespace Waffle.Server.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.Metrics;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Server.Core;

    /// <summary>
    /// Every value of one instrument, in the form Prometheus reads. Thread safe.
    /// </summary>
    internal sealed class MetricFamily
    {
        // Upper bounds in seconds, used for histograms that advise none.
        private static readonly double[] _DefaultBounds = new double[] { 0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 30, 60 };
        private static readonly double[] _ByteBounds = new double[] { 100, 1000, 10000, 100000, 1000000, 10000000, 100000000 };
        private readonly object _Lock = new object();
        private readonly Dictionary<string, double> _Values = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly Dictionary<string, MetricHistogram> _Histograms = new Dictionary<string, MetricHistogram>(StringComparer.Ordinal);
        private readonly string _Description;
        private readonly double[] _Bounds;

        /// <summary>
        /// Name in Prometheus form.
        /// </summary>
        internal string Name { get; }

        /// <summary>
        /// <c>counter</c>, <c>gauge</c> or <c>histogram</c>.
        /// </summary>
        internal string Type { get; }

        /// <summary>
        /// Whether values are read at every collection instead of being reported when they change.
        /// </summary>
        internal bool Observed { get; }

        /// <summary>
        /// Names of the series: the family itself, or the three parts of a histogram.
        /// </summary>
        internal IReadOnlyList<string> SeriesNames
        {
            get { return Type == "histogram" ? new List<string> { Name + "_bucket", Name + "_sum", Name + "_count" } : new List<string> { Name }; }
        }

        internal MetricFamily(Instrument instrument)
        {
            Require.NotNull(instrument, nameof(instrument));
            string kind = instrument.GetType().Name;
            Observed = instrument.IsObservable;
            Type = kind.StartsWith("Histogram", StringComparison.Ordinal) ? "histogram" : kind.StartsWith("Counter", StringComparison.Ordinal) || kind.StartsWith("ObservableCounter", StringComparison.Ordinal) ? "counter" : "gauge";
            // Gauges replace their value. Counters, and gauges that report changes, add to it.
            Adds = Type == "counter" || kind.Contains("UpDownCounter", StringComparison.Ordinal);
            Name = NameOf(instrument.Name, instrument.Unit, Type == "counter");
            _Description = instrument.Description ?? "";
            _Bounds = Advice(instrument) ?? (instrument.Unit == "By" ? _ByteBounds : _DefaultBounds);
        }

        private bool Adds { get; }

        /// <summary>
        /// Name of an instrument in Prometheus form: letters, digits and underscores, with its unit and <c>_total</c> for
        /// counters. Nothing is added that the name already ends with.
        /// </summary>
        /// <param name="name">Instrument name.</param>
        /// <param name="unit">Unit or null.</param>
        /// <param name="counter">Whether it is a counter.</param>
        /// <returns>Name.</returns>
        internal static string NameOf(string name, string? unit, bool counter)
        {
            Require.NotBlank(name, nameof(name));
            string ret = new string(name.Select(c => Char.IsAsciiLetterOrDigit(c) || c == '_' ? c : '_').ToArray());
            string suffix = unit == "s" ? "_seconds" : unit == "By" ? "_bytes" : "";
            if (!ret.EndsWith(suffix, StringComparison.Ordinal)) ret += suffix;
            return counter && !ret.EndsWith("_total", StringComparison.Ordinal) ? ret + "_total" : ret;
        }

        internal void Record(double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
        {
            string labels = Labels(tags);
            lock (_Lock)
            {
                if (Type == "histogram")
                {
                    if (!_Histograms.TryGetValue(labels, out MetricHistogram? histogram)) _Histograms[labels] = histogram = new MetricHistogram(_Bounds);
                    histogram.Record(value);
                }
                else
                {
                    _Values[labels] = Adds && _Values.TryGetValue(labels, out double before) ? before + value : value;
                }
            }
        }

        /// <summary>
        /// Forget observed values, so that a series that is no longer reported disappears.
        /// </summary>
        internal void BeginCollection()
        {
            if (!Observed) return;
            lock (_Lock) _Values.Clear();
        }

        internal void Render(StringBuilder text)
        {
            Require.NotNull(text, nameof(text));
            lock (_Lock)
            {
                if (_Values.Count < 1 && _Histograms.Count < 1) return;
                if (_Description.Length > 0) text.Append("# HELP ").Append(Name).Append(' ').Append(_Description.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal)).Append('\n');
                text.Append("# TYPE ").Append(Name).Append(' ').Append(Type).Append('\n');
                foreach (KeyValuePair<string, double> item in _Values) Line(text, Name, item.Key, item.Value);
                foreach (KeyValuePair<string, MetricHistogram> item in _Histograms)
                {
                    long count = 0;
                    for (int i = 0; i <= _Bounds.Length; i++)
                    {
                        count += item.Value.Counts[i];
                        string bound = "le=\"" + (i < _Bounds.Length ? Number(_Bounds[i]) : "+Inf") + "\"";
                        Line(text, Name + "_bucket", item.Key.Length > 0 ? item.Key + "," + bound : bound, count);
                    }
                    Line(text, Name + "_sum", item.Key, item.Value.Sum);
                    Line(text, Name + "_count", item.Key, count);
                }
            }
        }

        private static double[]? Advice(Instrument instrument)
        {
            if (instrument is Instrument<double> real) return real.Advice?.HistogramBucketBoundaries?.ToArray();
            if (instrument is Instrument<long> whole) return whole.Advice?.HistogramBucketBoundaries?.Select(b => (double)b).ToArray();
            return null;
        }

        private static string Labels(ReadOnlySpan<KeyValuePair<string, object?>> tags)
        {
            if (tags.Length < 1) return "";
            List<string> ret = new List<string>(tags.Length);
            foreach (KeyValuePair<string, object?> tag in tags)
            {
                string value = Convert.ToString(tag.Value, CultureInfo.InvariantCulture) ?? "";
                ret.Add(NameOf(tag.Key, null, false) + "=\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal) + "\"");
            }
            // The order in which a measurement names its labels does not matter.
            ret.Sort(StringComparer.Ordinal);
            return String.Join(",", ret);
        }

        private static void Line(StringBuilder text, string name, string labels, double value)
        {
            text.Append(name);
            if (labels.Length > 0) text.Append('{').Append(labels).Append('}');
            text.Append(' ').Append(Number(value)).Append('\n');
        }

        private static string Number(double value)
        {
            return Double.IsNaN(value) ? "NaN" : Double.IsPositiveInfinity(value) ? "+Inf" : Double.IsNegativeInfinity(value) ? "-Inf" : value.ToString("R", CultureInfo.InvariantCulture);
        }
    }
}
