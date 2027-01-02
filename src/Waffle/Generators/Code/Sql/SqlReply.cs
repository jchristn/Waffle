namespace Waffle.Generators.Code.Sql
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Graders;

    /// <summary>
    /// Finds the query, or the rows after ANSWER, in a reply.
    /// </summary>
    internal static class SqlReply
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);
        private static readonly Regex _Fence = new Regex(@"^[ \t>]*(?:```|~~~)[ \t]*(?<tag>[^\n`]*)\n(?<code>.*?)(?:^[ \t>]*(?:```|~~~)|\z)", RegexOptions.Singleline | RegexOptions.Multiline | RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Start = new Regex(@"^(?:\s|--[^\n]*\n|/\*.*?\*/|;|\()*(?:SELECT|WITH|VALUES)\b", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Answer = new Regex(@"^[\s>*_`#-]*ANSWER[\s*_`]*:[*_`]*(?<v>.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Ruler = new Regex(@"^[\s|:+-]*-{2,}[\s|:+-]*$", RegexOptions.CultureInvariant, _Timeout);

        /// <summary>
        /// The query of a reply: the last block of code that starts as a query, or the reply itself when it has no block.
        /// </summary>
        internal static string? Query(string reply)
        {
            string text = reply.Replace("\r\n", "\n", StringComparison.Ordinal);
            List<Match> blocks = _Fence.Matches(text).ToList();
            if (blocks.Count < 1) return _Start.IsMatch(text) ? text.Trim() : null;
            // A block marked as SQL counts as it is, so that a statement that is not a query is refused and not overlooked.
            Match? last = blocks.LastOrDefault(b => b.Groups["tag"].Value.Trim().StartsWith("sql", StringComparison.OrdinalIgnoreCase)) ?? blocks.LastOrDefault(b => _Start.IsMatch(b.Groups["code"].Value));
            return last?.Groups["code"].Value.Trim();
        }

        /// <summary>
        /// The rows after the last ANSWER: on its line, separated by semicolons, or on the lines below it, also as a table.
        /// Null when there are none.
        /// </summary>
        internal static List<List<object?>>? Rows(string reply, int columns)
        {
            List<string> lines = ResponseText.Lines(reply);
            int at = lines.FindLastIndex(_Answer.IsMatch);
            if (at < 0) return null;
            string value = Clean(_Answer.Match(lines[at]).Groups["v"].Value);
            List<string> rows = new List<string>();
            if (value.Length > 0) rows = Split(value, columns);
            // Rows below the line, or more of them when the first stands behind ANSWER.
            bool below = value.Length < 1;
            List<string> more = new List<string>();
            for (int i = at + 1; i < lines.Count; i++)
            {
                string line = lines[i].Trim();
                if (line.StartsWith("```", StringComparison.Ordinal)) continue;
                if (line.Length < 1)
                {
                    if (more.Count > 0) break;
                    continue;
                }
                more.Add(line);
            }
            int ruler = more.FindIndex(l => _Ruler.IsMatch(l));
            if (ruler >= 0) more.RemoveRange(0, ruler + 1);
            if (below) foreach (string line in more) rows.AddRange(Split(Clean(line), columns));
            else if (value.EndsWith(';') || (more.Count > 0 && more.All(l => Cells(Clean(l)).Count == columns && columns > 1 && rows.Count == 1))) foreach (string line in more) rows.AddRange(Split(Clean(line), columns));
            rows.RemoveAll(r => r.Trim(' ', '|', ',').Length < 1);
            return rows.Count < 1 ? null : rows.Select(r => Cells(r).Select(Read).ToList()).ToList();
        }

        private static List<string> Split(string value, int columns)
        {
            // (Ana, 3), (Ben, 2) and [["Ana", 3], ["Ben", 2]]
            foreach (string pattern in new string[] { @"\(([^()]*)\)", @"\[([^\[\]]*)\]" })
            {
                List<string> groups = Regex.Matches(value, pattern, RegexOptions.CultureInvariant, _Timeout).Select(m => m.Groups[1].Value).ToList();
                string outside = Regex.Replace(value, pattern, "", RegexOptions.CultureInvariant, _Timeout).Trim(' ', ',', ';', '[', ']', '|');
                if (groups.Count > 0 && outside.Length < 1) return columns == 1 && groups.Count == 1 ? groups[0].Split(',', ';').ToList() : groups;
            }
            if (value.Contains(';', StringComparison.Ordinal)) return value.Split(';').ToList();
            return columns == 1 ? value.Split(',').ToList() : new List<string> { value };
        }

        private static List<string> Cells(string row)
        {
            string r = Regex.Replace(row.Trim(), @"^(?:[-*]|\d+[.)])\s+", "", RegexOptions.CultureInvariant, _Timeout).Trim(' ', '|', '(', ')', '[', ']', ';');
            return (r.Contains('|', StringComparison.Ordinal) ? r.Split('|') : r.Split(',')).Select(c => c.Trim(' ', '\'', '"', '`', '*')).ToList();
        }

        private static object? Read(string cell)
        {
            if (cell.Equals("null", StringComparison.OrdinalIgnoreCase) || cell.Equals("none", StringComparison.OrdinalIgnoreCase) || cell.Length < 1) return null;
            return Int64.TryParse(cell, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long n) ? n : cell;
        }

        private static string Clean(string value)
        {
            return value.Trim().Trim('*', '`', '_', ' ').TrimEnd('.').Trim();
        }
    }
}
