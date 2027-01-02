namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Generators.AgentShared;
    using Waffle.Graders;

    /// <summary>
    /// Splits a reply into statements, with the headings and list items that each belongs to. Thread safe (stateless).
    /// </summary>
    internal static class UnitReader
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);
        private static readonly Regex _Heading = new Regex(@"^\s{0,3}(#{1,6})\s+(.*\S)\s*$", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Item = new Regex(@"^(\s*)(?:[-*+\u2022]|\d+[.)])\s+(?:\[[ xX]\]\s+)?(.*\S)\s*$", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Rule = new Regex(@"^\s*\|?[\s:|-]*-{2,}[\s:|-]*$", RegexOptions.CultureInvariant, _Timeout);

        internal static List<TextUnit> Read(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            List<string> raw = ResponseText.Lines(text);
            List<string> lines = raw.Select(ClaimReader.Plain).ToList();
            List<TextUnit> ret = new List<TextUnit>();
            List<KeyValuePair<int, string>> headings = new List<KeyValuePair<int, string>>();
            List<KeyValuePair<int, string>> items = new List<KeyValuePair<int, string>>();
            List<string> columns = new List<string>();
            string? lead = null;
            int last = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i];
                // The marks of a list and of a heading are read from the line as it was written.
                Match heading = _Heading.Match(raw[i]);
                Match item = _Item.Match(raw[i]);
                if (line.Trim().Length < 1)
                {
                    columns = new List<string>();
                    last = -1;
                    continue;
                }
                if (raw[i].TrimStart().StartsWith("```", StringComparison.Ordinal)) continue;
                if (heading.Success)
                {
                    int level = heading.Groups[1].Length;
                    headings.RemoveAll(h => h.Key >= level);
                    string title = ClaimReader.Plain(heading.Groups[2].Value).Trim();
                    ret.Add(new TextUnit(title, headings.Select(h => h.Value).ToList(), new List<string>(), -1));
                    headings.Add(new KeyValuePair<int, string>(level, title));
                    items.Clear();
                    lead = null;
                    last = -1;
                    continue;
                }
                if (line.Contains('|') && !item.Success)
                {
                    if (_Rule.IsMatch(raw[i])) continue;
                    List<string> cells = Cells(line);
                    bool head = i + 1 < raw.Count && _Rule.IsMatch(raw[i + 1]) && raw[i + 1].Contains('-');
                    if (head) columns = cells;
                    else ret.Add(new TextUnit(String.Join(" | ", cells), Above(headings, lead, new List<KeyValuePair<int, string>>()), cells.Count == columns.Count ? columns : new List<string>(), -1));
                    continue;
                }
                string content = line.Trim();
                if (item.Success)
                {
                    int indent = item.Groups[1].Value.Replace("\t", "    ", StringComparison.Ordinal).Length;
                    items.RemoveAll(x => x.Key >= indent);
                    content = ClaimReader.Plain(item.Groups[2].Value).Trim();
                    last = Add(ret, content, Above(headings, lead, items), -1);
                    items.Add(new KeyValuePair<int, string>(indent, content));
                    continue;
                }
                bool inItem = items.Count > 0 && last >= 0 && raw[i].Length > 0 && Char.IsWhiteSpace(raw[i][0]);
                if (!inItem)
                {
                    items.Clear();
                    // A line that ends with a colon, or a bold line, stands over what follows.
                    bool over = content.EndsWith(':') || Regex.IsMatch(raw[i].Trim(), @"^(\*\*|__)[^*_]+\1:?$", RegexOptions.CultureInvariant, _Timeout);
                    lead = over ? content : IsListNext(raw, i) || IsInList(raw, i) ? lead : null;
                }
                last = Add(ret, content, Above(headings, inItem ? lead : null, items), last);
            }
            return ret;
        }

        // Every clause of a statement with its place, split at semicolons, commas and joining words.
        internal static List<TextMark> Clauses(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            List<TextMark> ret = new List<TextMark>();
            int start = 0;
            foreach (Match m in Regex.Matches(text, @"\s*[;|]\s*|,\s+(?:(?:and|while|whereas|but)\s+)?|\s+(?:while|whereas|but|and)\s+|\s+-\s+(?=\p{Lu}[^-]*:)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout))
            {
                if (m.Index > start) ret.Add(new TextMark(start, m.Index - start, 0, 0));
                start = m.Index + m.Length;
            }
            if (start < text.Length) ret.Add(new TextMark(start, text.Length - start, 0, 0));
            return ret;
        }

        private static int Add(List<TextUnit> units, string content, List<string> above, int previous)
        {
            // The point of an initial, as in "P. Okafor", ends no sentence.
            content = Regex.Replace(content, @"(?<![\p{L}\p{N}])(\p{Lu})\.(?=\s\p{Lu}\p{Ll})", "$1 ", RegexOptions.CultureInvariant, _Timeout);
            foreach (string sentence in ResponseText.Sentences(content))
            {
                units.Add(new TextUnit(sentence, above, new List<string>(), previous));
                previous = units.Count - 1;
            }
            return previous;
        }

        private static List<string> Above(List<KeyValuePair<int, string>> headings, string? lead, List<KeyValuePair<int, string>> items)
        {
            List<string> ret = headings.Select(h => h.Value).ToList();
            if (lead != null) ret.Add(lead);
            ret.AddRange(items.Select(i => i.Value));
            return ret;
        }

        private static bool IsListNext(List<string> lines, int at)
        {
            return at + 1 < lines.Count && _Item.IsMatch(lines[at + 1]);
        }

        private static bool IsInList(List<string> lines, int at)
        {
            return at > 0 && _Item.IsMatch(lines[at - 1]);
        }

        private static List<string> Cells(string line)
        {
            string l = line.Trim();
            if (l.StartsWith('|')) l = l.Substring(1);
            if (l.EndsWith('|')) l = l.Substring(0, l.Length - 1);
            return l.Split('|').Select(c => c.Trim()).ToList();
        }
    }
}
