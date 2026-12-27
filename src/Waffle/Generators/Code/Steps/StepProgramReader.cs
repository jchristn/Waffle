namespace Waffle.Generators.Code.Steps
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;

    /// <summary>
    /// Reads a step program from the JSON of a reply. Thread safe (stateless).
    /// </summary>
    public static class StepProgramReader
    {
        /// <summary>
        /// Deepest nesting of the JSON. A program needs two levels.
        /// </summary>
        public const int MaxDepth = 8;

        /// <summary>
        /// The comparisons of a keep step.
        /// </summary>
        public static readonly IReadOnlyList<string> Comparisons = new string[] { "==", "!=", "<", "<=", ">", ">=" };

        /// <summary>
        /// Find the JSON array in a reply: the last code block that starts with a bracket, otherwise the text from the first
        /// line that starts with a bracket to the last bracket.
        /// </summary>
        /// <param name="response">Reply. Not null.</param>
        /// <returns>JSON text, or null when there is none.</returns>
        public static string? Find(string response)
        {
            ArgumentNullException.ThrowIfNull(response);
            string text = response.Replace("\r\n", "\n", StringComparison.Ordinal);
            string[] lines = text.Split('\n');
            string? found = null;
            int open = -1;
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].TrimStart();
                if (!t.StartsWith("```", StringComparison.Ordinal) && !t.StartsWith("~~~", StringComparison.Ordinal)) continue;
                if (open >= 0)
                {
                    string inner = String.Join("\n", lines, open + 1, i - open - 1).Trim();
                    if (inner.StartsWith('[')) found = inner;
                    open = -1;
                }
                else open = i;
            }
            if (found != null) return found;
            // Without a complete code block, take the array from the plain text. A block that is cut off ends here too.
            int first = Array.FindIndex(lines, l => l.TrimStart().StartsWith('['));
            if (first < 0) return null;
            string rest = String.Join("\n", lines, first, lines.Length - first).Trim();
            int last = rest.LastIndexOf(']');
            return last < 0 ? rest : rest.Substring(0, last + 1);
        }

        /// <summary>
        /// Read a program.
        /// </summary>
        /// <param name="json">JSON array of steps. Not null.</param>
        /// <param name="names">Operation name by kind. Not null.</param>
        /// <param name="limits">Limits. Not null.</param>
        /// <returns>Steps.</returns>
        /// <exception cref="StepProgramException">Not a valid program.</exception>
        public static List<StepInstruction> Read(string json, IReadOnlyDictionary<StepKindEnum, string> names, StepLimits limits)
        {
            ArgumentNullException.ThrowIfNull(json);
            ArgumentNullException.ThrowIfNull(names);
            ArgumentNullException.ThrowIfNull(limits);
            if (json.Length > limits.MaxProgramLength) throw new StepProgramException("the program is longer than " + limits.MaxProgramLength + " characters");
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = MaxDepth, AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Array) throw new StepProgramException("the program is not a JSON array");
                    if (doc.RootElement.GetArrayLength() > limits.MaxSteps) throw new StepProgramException("more than " + limits.MaxSteps + " steps");
                    List<StepInstruction> ret = new List<StepInstruction>();
                    foreach (JsonElement e in doc.RootElement.EnumerateArray())
                    {
                        try
                        {
                            ret.Add(Step(e, names, limits));
                        }
                        catch (StepProgramException ex)
                        {
                            throw new StepProgramException("step " + (ret.Count + 1) + ": " + ex.Message, ex);
                        }
                    }
                    return ret;
                }
            }
            catch (JsonException e)
            {
                throw new StepProgramException("the program is not valid JSON: " + e.Message, e);
            }
            catch (InvalidOperationException e)
            {
                // A text with half of a surrogate pair parses, but cannot be read.
                throw new StepProgramException("the program has a text that cannot be read", e);
            }
        }

        private static StepInstruction Step(JsonElement e, IReadOnlyDictionary<StepKindEnum, string> names, StepLimits limits)
        {
            if (e.ValueKind != JsonValueKind.Object) throw new StepProgramException("not a JSON object");
            string name = Text(e, "step", limits);
            if (!names.Values.Contains(name)) throw new StepProgramException("there is no operation '" + name + "'");
            StepInstruction s = new StepInstruction { Kind = names.First(n => n.Value == name).Key };
            List<string> allowed = new List<string> { "step" };
            switch (s.Kind)
            {
                case StepKindEnum.Keep:
                    s.Field = Text(e, "field", limits);
                    s.Operator = Choice(e, "is", Comparisons, limits);
                    bool column = e.TryGetProperty("column", out _);
                    if (column == e.TryGetProperty("value", out _)) throw new StepProgramException("needs either \"value\" or \"column\"");
                    if (column) s.Other = Text(e, "column", limits);
                    else s.Left = Value(e, "value", limits);
                    allowed.AddRange(new string[] { "field", "is", "column", "value" });
                    break;
                case StepKindEnum.Derive:
                    s.Field = Text(e, "make", limits);
                    s.Left = Value(e, "left", limits);
                    s.Operator = Choice(e, "sign", new string[] { "+", "-", "*" }, limits);
                    s.Right = Value(e, "right", limits);
                    allowed.AddRange(new string[] { "make", "left", "sign", "right" });
                    break;
                case StepKindEnum.Sort:
                    s.Field = Text(e, "by", limits);
                    s.Operator = Choice(e, "order", new string[] { "up", "down" }, limits);
                    allowed.AddRange(new string[] { "by", "order" });
                    break;
                case StepKindEnum.Take:
                    StepValue count = Value(e, "count", limits);
                    if (count.Text != null || count.Number < 0 || count.Number > Int32.MaxValue || Decimal.Truncate(count.Number) != count.Number) throw new StepProgramException("\"count\" must be a whole number that is not negative");
                    s.Count = (int)count.Number;
                    allowed.Add("count");
                    break;
                case StepKindEnum.Group:
                    s.Field = Text(e, "by", limits);
                    s.Other = Text(e, "make", limits);
                    s.Operator = Choice(e, "using", new string[] { "sum", "count", "max", "min" }, limits);
                    if (s.Operator != "count") s.Left = new StepValue(Text(e, "of", limits));
                    allowed.AddRange(new string[] { "by", "make", "using", "of" });
                    break;
                default:
                    s.Other = Text(e, "table", limits);
                    s.Field = Text(e, "by", limits);
                    allowed.AddRange(new string[] { "table", "by" });
                    break;
            }
            foreach (JsonProperty p in e.EnumerateObject())
                if (!allowed.Contains(p.Name)) throw new StepProgramException("'" + name + "' has no key '" + p.Name + "'");
            return s;
        }

        private static StepValue Value(JsonElement e, string key, StepLimits limits)
        {
            JsonElement v;
            if (!e.TryGetProperty(key, out v)) throw new StepProgramException("the key \"" + key + "\" is missing");
            if (v.ValueKind == JsonValueKind.String)
            {
                string text = v.GetString() ?? "";
                if (text.Length > limits.MaxTextLength) throw new StepProgramException("\"" + key + "\" is longer than " + limits.MaxTextLength + " characters");
                return new StepValue(text);
            }
            decimal number;
            if (v.ValueKind != JsonValueKind.Number) throw new StepProgramException("\"" + key + "\" must be a text or a number");
            if (!v.TryGetDecimal(out number) || Math.Abs(number) > StepProgramRunner.MaxNumber) throw new StepProgramException("the number in \"" + key + "\" is too large");
            return new StepValue(number);
        }

        private static string Text(JsonElement e, string key, StepLimits limits)
        {
            string? text = Value(e, key, limits).Text;
            if (String.IsNullOrEmpty(text)) throw new StepProgramException("\"" + key + "\" must be a text that is not empty");
            return text;
        }

        private static string Choice(JsonElement e, string key, IReadOnlyList<string> choices, StepLimits limits)
        {
            string text = Text(e, key, limits);
            return choices.Contains(text) ? text : throw new StepProgramException("\"" + key + "\" must be one of " + String.Join(" ", choices));
        }
    }
}
