namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Compares the queries of Grafana dashboards with the metrics a server writes.
    /// </summary>
    public sealed class QueryChecker
    {
        private const string _Identifier = "[a-zA-Z_][a-zA-Z0-9_]*";
        private static readonly HashSet<string> _Words = new HashSet<string>(StringComparer.Ordinal)
        {
            "sum", "max", "min", "avg", "count", "topk", "rate", "increase", "delta", "histogram_quantile", "vector", "by", "or", "and", "unless", "label_values"
        };

        private readonly HashSet<string> _Metrics;
        private readonly Dictionary<string, HashSet<string>> _Labels = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        private readonly IReadOnlyDictionary<string, IReadOnlyCollection<string>> _LabelValues;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="metrics">Names of every series.</param>
        /// <param name="text">Metrics in Prometheus format, which show the labels.</param>
        /// <param name="values">Every value of labels that have a fixed set of them.</param>
        public QueryChecker(IEnumerable<string> metrics, string text, IReadOnlyDictionary<string, IReadOnlyCollection<string>> values)
        {
            ArgumentNullException.ThrowIfNull(metrics);
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(values);
            _Metrics = new HashSet<string>(metrics, StringComparer.Ordinal) { "up" };
            _LabelValues = values;
            _Labels["up"] = new HashSet<string> { "job", "instance" };
            foreach (string line in text.Split('\n').Where(l => l.Length > 0 && l[0] != '#'))
            {
                Match name = Regex.Match(line, "^" + _Identifier);
                if (!_Labels.TryGetValue(name.Value, out HashSet<string>? labels)) _Labels[name.Value] = labels = new HashSet<string>(StringComparer.Ordinal) { "job", "instance" };
                foreach (Match label in Regex.Matches(line, "[{,](" + _Identifier + ")=\"")) labels.Add(label.Groups[1].Value);
            }
        }

        /// <summary>
        /// What is wrong with a query for Prometheus.
        /// </summary>
        /// <param name="query">Query.</param>
        /// <param name="legend">Legend, whose labels must be in the result.</param>
        /// <returns>Problems. Empty when the query fits.</returns>
        public List<string> Problems(string query, string legend = "")
        {
            ArgumentNullException.ThrowIfNull(query);
            ArgumentNullException.ThrowIfNull(legend);
            List<string> ret = new List<string>();
            HashSet<string> known = new HashSet<string>(StringComparer.Ordinal);
            string rest = Regex.Replace(query, "(" + _Identifier + @")\{([^}]*)\}", selector =>
            {
                string metric = selector.Groups[1].Value;
                if (!_Metrics.Contains(metric)) ret.Add("unknown metric " + metric);
                else if (!_Labels.TryGetValue(metric, out HashSet<string>? labels)) ret.Add("the test has no measurement of " + metric);
                else
                {
                    known.UnionWith(labels);
                    foreach (Match m in Regex.Matches(selector.Groups[2].Value, "(" + _Identifier + ")(=~|!~|!=|=)\"([^\"]*)\"")) Matcher(metric, labels, m, ret);
                }
                return " ";
            });
            // label_values(metric, label)
            rest = Regex.Replace(rest, @"label_values\((" + _Identifier + @"),\s*(" + _Identifier + @")\)", values =>
            {
                if (!_Labels.TryGetValue(values.Groups[1].Value, out HashSet<string>? labels)) ret.Add("unknown metric " + values.Groups[1].Value);
                else if (!labels.Contains(values.Groups[2].Value)) ret.Add("unknown label " + values.Groups[2].Value + " of " + values.Groups[1].Value);
                return " ";
            });
            HashSet<string>? grouped = null;
            rest = Regex.Replace(rest, @"\bby\s*\(([^)]*)\)", by =>
            {
                grouped ??= new HashSet<string>(StringComparer.Ordinal);
                foreach (string label in by.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!known.Contains(label)) ret.Add("unknown label " + label);
                    grouped.Add(label);
                }
                return " ";
            });
            rest = Regex.Replace(rest, @"\[[^\]]*\]", " ");
            foreach (Match word in Regex.Matches(rest, @"(?<![\w.])" + _Identifier)) if (!_Words.Contains(word.Value)) ret.Add("unknown word or a metric without braces: " + word.Value);
            foreach (Match label in Regex.Matches(legend, @"\{\{(.*?)\}\}")) if (!(grouped ?? known).Contains(label.Groups[1].Value)) ret.Add("the legend shows " + label.Groups[1].Value + ", which the result does not have");
            return ret;
        }

        private void Matcher(string metric, HashSet<string> labels, Match matcher, List<string> problems)
        {
            string label = matcher.Groups[1].Value;
            string value = matcher.Groups[3].Value;
            if (!labels.Contains(label)) problems.Add("unknown label " + label + " of " + metric);
            else if (!value.Contains('$') && _LabelValues.TryGetValue(label, out IReadOnlyCollection<string>? values))
            {
                foreach (string part in value.Split('|')) if (!values.Contains(part)) problems.Add("unknown value " + part + " of " + label);
            }
        }
    }
}
