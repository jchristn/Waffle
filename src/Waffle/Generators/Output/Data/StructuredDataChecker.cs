namespace Waffle.Generators.Output.Data
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Graders.Checkers;

    /// <summary>
    /// structuredData: the whole reply is one document in Args format (json, jsonl or yaml) that equals Args expected, a
    /// JSON value. Results: &lt;id&gt;.parse (nothing but the document, and it can be read), &lt;id&gt;.shape (the keys and
    /// the types, and the order of the keys with Args keyOrder true) and &lt;id&gt;.values (every value, text letter for
    /// letter). In the expected value, {"$json": v} is text that holds the JSON of v and {"$csv": [[...]]} text that holds
    /// these rows as CSV; both are compared after they are read. Thread safe (stateless).
    /// </summary>
    public class StructuredDataChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "structuredData";

        private static readonly Regex _Fence = new Regex(@"^[ \t]*(?:```|~~~)[^\n]*\n(.*?)\n?[ \t]*(?:```|~~~)[ \t]*$", RegexOptions.Singleline | RegexOptions.Multiline | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Dictionary<string, string> args = context.Check.Args ?? new Dictionary<string, string>();
            string? format;
            string? expected;
            if (!args.TryGetValue("format", out format) || !args.TryGetValue("expected", out expected) || format != "json" && format != "jsonl" && format != "yaml")
                throw new GraderException("structuredData check '" + context.Check.Id + "' needs Args[\"format\"] (json, jsonl or yaml) and Args[\"expected\"].");
            DataNode want;
            try
            {
                want = DataNode.ReadJson(expected);
            }
            catch (JsonException e)
            {
                throw new GraderException("structuredData check '" + context.Check.Id + "' has invalid Args[\"expected\"]: " + e.Message, e);
            }

            string text = (context.Response ?? "").Replace("\r\n", "\n", StringComparison.Ordinal).Trim('\n', ' ', '\t', '\ufeff');
            string? problem = null;
            MatchCollection fenced = _Fence.Matches(text);
            if (fenced.Count > 0)
            {
                // The content is judged on its own: a fence is one mistake.
                problem = fenced[0].Length == text.Length ? "the document stands in a code fence" : "there is more than the document";
                text = fenced.OrderByDescending(f => f.Length).First().Groups[1].Value;
            }
            DataNode? got = null;
            try
            {
                got = Read(format, text);
            }
            catch (Exception e) when (e is JsonException || e is FormatException || e is InvalidOperationException)
            {
                problem = (problem == null ? "" : problem + "; ") + "cannot be read: " + e.Message;
            }
            List<string> shape = new List<string>();
            List<string> values = new List<string>();
            if (got == null)
            {
                shape.Add("nothing to compare");
                values.Add("nothing to compare");
            }
            else Compare(got, want, "", args.TryGetValue("keyOrder", out string? order) && order == "true", shape, values);
            string id = context.Check.Id;
            return new List<CheckResult>
            {
                CheckResults.Make(context.Check, id + ".parse", problem == null, "checker", problem ?? "can be read"),
                CheckResults.Make(context.Check, id + ".shape", shape.Count < 1, "checker", Say(shape, "all keys and types are right")),
                CheckResults.Make(context.Check, id + ".values", values.Count < 1, "checker", Say(values, "all values are right"))
            };
        }

        private static DataNode Read(string format, string text)
        {
            if (format == "yaml") return StrictYaml.Read(text);
            if (format == "json") return DataNode.ReadJson(text);
            List<DataNode> lines = new List<DataNode>();
            string[] all = text.Split('\n');
            for (int i = 0; i < all.Length; i++)
            {
                if (String.IsNullOrWhiteSpace(all[i])) continue;
                string where = "line " + (i + 1).ToString(CultureInfo.InvariantCulture);
                try
                {
                    DataNode one = DataNode.ReadJson(all[i]);
                    if (one.Kind != DataKindEnum.Object) throw new FormatException(where + " is not an object");
                    lines.Add(one);
                }
                catch (JsonException e)
                {
                    throw new FormatException(where + " is not a complete JSON object", e);
                }
            }
            return DataNode.List(lines);
        }

        private static void Compare(DataNode got, DataNode want, string path, bool order, List<string> shape, List<string> values)
        {
            string at = path.Length < 1 ? "the document" : path;
            string? held = want.Held();
            if (held != null)
            {
                DataNode inner = want.Members[0].Value;
                if (got.Kind != DataKindEnum.Text)
                {
                    Both(at + " is " + Kind(got) + ", expected text", shape, values);
                    return;
                }
                if (want.Members[0].Key == DataNode.JsonMark)
                {
                    try
                    {
                        Compare(DataNode.ReadJson(got.Value), inner, at + " (the JSON in it)", order, shape, values);
                    }
                    catch (JsonException)
                    {
                        Both(at + " does not hold JSON", shape, values);
                    }
                    return;
                }
                List<List<string>> rows = CsvParser.Parse(got.Value, out string? error);
                if (error != null) Both(at + " does not hold CSV: " + error, shape, values);
                else Compare(DataNode.List(rows.Select(r => DataNode.Texts(r))), inner, at + " (the CSV in it)", order, shape, values);
                return;
            }
            if (got.Kind != want.Kind)
            {
                string said = at + " is " + Kind(got) + ", expected " + Kind(want);
                shape.Add(said);
                bool same = got.Value == want.Value && got.Kind != DataKindEnum.Null && want.Kind != DataKindEnum.Null && want.Kind != DataKindEnum.List && want.Kind != DataKindEnum.Object && got.Kind != DataKindEnum.List && got.Kind != DataKindEnum.Object;
                if (!same) values.Add(said);
                return;
            }
            if (got.Doubt != null) shape.Add(at + " is " + got.Value + " without quotes: " + got.Doubt);
            switch (want.Kind)
            {
                case DataKindEnum.Object:
                    foreach (string k in got.DoubtfulKeys) shape.Add("the key " + k + " of " + at + " needs quotes");
                    foreach (KeyValuePair<string, DataNode> m in want.Members)
                    {
                        DataNode? g = got.Get(m.Key);
                        string inside = path.Length < 1 ? m.Key : path + "." + m.Key;
                        if (g == null) Both(inside + " is missing", shape, values);
                        else Compare(g, m.Value, inside, order, shape, values);
                    }
                    List<string> extra = got.Members.Select(m => m.Key).Where(k => want.Get(k) == null).ToList();
                    if (extra.Count > 0) shape.Add(at + " has the extra key " + extra[0]);
                    else if (order && got.Members.Count == want.Members.Count && !got.Members.Select(m => m.Key).SequenceEqual(want.Members.Select(m => m.Key), StringComparer.Ordinal)) shape.Add("the keys of " + at + " are in another order");
                    return;
                case DataKindEnum.List:
                    if (got.Items.Count != want.Items.Count) values.Add(at + " has " + got.Items.Count + " items, expected " + want.Items.Count);
                    if (got.Items.Count < 1 && want.Items.Count > 0) shape.Add(at + " is empty");
                    for (int i = 0; i < Math.Min(got.Items.Count, want.Items.Count); i++) Compare(got.Items[i], want.Items[i], path + "[" + (i + 1).ToString(CultureInfo.InvariantCulture) + "]", order, shape, values);
                    return;
                case DataKindEnum.Number:
                    if (got.Value != want.Value && Math.Abs(Double.Parse(got.Value, NumberStyles.Float, CultureInfo.InvariantCulture) - Double.Parse(want.Value, NumberStyles.Float, CultureInfo.InvariantCulture)) > 1e-9) values.Add(at + " is " + got.Value + ", expected " + want.Value);
                    return;
                default:
                    if (got.Value != want.Value) values.Add(at + " is " + ResponseText.Quote(got.Value) + ", expected " + ResponseText.Quote(want.Value));
                    return;
            }
        }

        private static void Both(string what, List<string> shape, List<string> values)
        {
            shape.Add(what);
            values.Add(what);
        }

        private static string Say(List<string> problems, string fine)
        {
            return problems.Count < 1 ? fine : String.Join("; ", problems.Take(3)) + (problems.Count > 3 ? "; and " + (problems.Count - 3) + " more" : "");
        }

        private static string Kind(DataNode n)
        {
            switch (n.Kind)
            {
                case DataKindEnum.Null: return "null";
                case DataKindEnum.Boolean: return "true or false";
                case DataKindEnum.Number: return "a number";
                case DataKindEnum.Text: return "text";
                case DataKindEnum.List: return "a list";
                default: return "an object";
            }
        }
    }
}
