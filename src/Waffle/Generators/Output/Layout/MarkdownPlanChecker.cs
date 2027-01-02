namespace Waffle.Generators.Output.Layout
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Generators.Output.Data;
    using Waffle.Graders;

    /// <summary>
    /// markdownPlan: a Markdown document with exactly the blocks of Args expected, a JSON list: {"h": level, "text": t} is
    /// a heading, {"table": [[...]]} a table with its header row, {"list": [...]} a bullet list, {"tasks": [...]} a list of
    /// boxes whose items start with "x " or "- ", {"code": language, "text": t} a code block and {"free": n} a paragraph of n
    /// sentences. Results: &lt;id&gt;.headings, &lt;id&gt;.place (which kinds of blocks stand under each heading, and the
    /// sentences of free text), and for the kinds that are expected &lt;id&gt;.tables, &lt;id&gt;.lists and &lt;id&gt;.code.
    /// The look of bullets, of tables and of blank lines is free. Thread safe (stateless).
    /// </summary>
    public class MarkdownPlanChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "markdownPlan";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? text = null;
            DataNode want;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("expected", out text)) throw new GraderException("markdownPlan check '" + context.Check.Id + "' needs Args[\"expected\"].");
            try
            {
                want = DataNode.ReadJson(text);
            }
            catch (JsonException e)
            {
                throw new GraderException("markdownPlan check '" + context.Check.Id + "' has invalid Args[\"expected\"]: " + e.Message, e);
            }
            List<DataNode> got = Blocks(context.Response ?? "");
            List<CheckResult> ret = new List<CheckResult>();
            ret.Add(One(context, "headings", Difference(Of(got, "h"), Of(want.Items, "h"), "heading")));
            ret.Add(One(context, "place", Place(got, want.Items)));
            if (Of(want.Items, "table").Count > 0) ret.Add(One(context, "tables", Difference(Of(got, "table"), Of(want.Items, "table"), "table")));
            if (Lists(want.Items).Count > 0) ret.Add(One(context, "lists", Difference(Lists(got), Lists(want.Items), "list")));
            if (Of(want.Items, "code").Count > 0) ret.Add(One(context, "code", Difference(Of(got, "code"), Of(want.Items, "code"), "code block")));
            return ret;
        }

        private static List<DataNode> Of(List<DataNode> blocks, string kind)
        {
            return blocks.Where(b => b.Members[0].Key == kind).ToList();
        }

        private static List<DataNode> Lists(List<DataNode> blocks)
        {
            return blocks.Where(b => b.Members[0].Key == "list" || b.Members[0].Key == "tasks").ToList();
        }

        private static string? Difference(List<DataNode> got, List<DataNode> want, string what)
        {
            for (int i = 0; i < Math.Max(got.Count, want.Count); i++)
            {
                if (i >= got.Count) return what + " " + (i + 1) + " is missing: " + want[i].ToJson(false);
                if (i >= want.Count) return "one " + what + " too many: " + got[i].ToJson(false);
                string g = got[i].ToJson(false);
                string w = want[i].ToJson(false);
                int at = 0;
                while (at < g.Length && at < w.Length && g[at] == w[at]) at++;
                int from = Math.Max(0, at - 20);
                if (g != w) return what + " " + (i + 1) + " has ..." + g.Substring(Math.Min(from, g.Length)) + ", expected ..." + w.Substring(Math.Min(from, w.Length));
            }
            return null;
        }

        private static string? Place(List<DataNode> got, List<DataNode> want)
        {
            string g = String.Join(" ", got.Select(Kind));
            string w = String.Join(" ", want.Select(Kind));
            return g == w ? null : "the document is made of " + g + ", expected " + w;
        }

        private static string Kind(DataNode block)
        {
            string key = block.Members[0].Key;
            return key == "h" ? "h" + block.Members[0].Value.Value : key == "free" ? "text(" + block.Members[0].Value.Value + ")" : key;
        }

        internal static List<DataNode> Blocks(string reply)
        {
            List<string> lines = ResponseText.Lines(reply).Select(l => l.TrimEnd()).ToList();
            List<string> full = lines.Where(l => l.Length > 0).ToList();
            // A fence around everything is the wrapping of the reply, not a part of the document.
            if (full.Count > 2 && Regex.IsMatch(full[0], @"^\s*(`{3,}|~{3,})\s*(markdown|md)?$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, LayoutText.Timeout) && full[^1].Trim() == full[0].Trim().Substring(0, full[0].Trim().LastIndexOf(full[0].Trim()[0]) + 1))
            {
                int first = lines.IndexOf(full[0]);
                int last = lines.LastIndexOf(full[^1]);
                lines = lines.Skip(first + 1).Take(last - first - 1).ToList();
            }
            List<DataNode> ret = new List<DataNode>();
            List<string> paragraph = new List<string>();
            int i = 0;
            while (i < lines.Count)
            {
                string line = lines[i];
                Match fence = Regex.Match(line, @"^\s*(`{3,}|~{3,})\s*(\S*)\s*$", RegexOptions.CultureInvariant, LayoutText.Timeout);
                Match heading = Regex.Match(line, @"^ {0,3}(#{1,6})\s+(.*?)\s*#*$", RegexOptions.CultureInvariant, LayoutText.Timeout);
                Match bullet = Regex.Match(line, @"^\s*[-*+]\s+(\S.*)$", RegexOptions.CultureInvariant, LayoutText.Timeout);
                bool rule = Regex.IsMatch(line, @"^\s*([-*_])(\s*\1){2,}$", RegexOptions.CultureInvariant, LayoutText.Timeout);
                bool table = line.Contains('|') && i + 1 < lines.Count && lines[i + 1].Contains('-') && Regex.IsMatch(lines[i + 1], @"^[\s|:-]+$", RegexOptions.CultureInvariant, LayoutText.Timeout);
                if (line.Trim().Length < 1 || rule || fence.Success || heading.Success || bullet.Success || table) End(ret, paragraph);
                if (line.Trim().Length < 1 || rule) i++;
                else if (fence.Success)
                {
                    List<string> code = new List<string>();
                    for (i++; i < lines.Count && !lines[i].TrimStart().StartsWith(fence.Groups[1].Value, StringComparison.Ordinal); i++) code.Add(lines[i]);
                    i++;
                    ret.Add(DataNode.Object().With("code", fence.Groups[2].Value.ToLowerInvariant()).With("text", String.Join("\n", code).Trim('\n')));
                }
                else if (heading.Success)
                {
                    ret.Add(DataNode.Object().With("h", heading.Groups[1].Value.Length).With("text", Inline(heading.Groups[2].Value.Replace("**", "", StringComparison.Ordinal))));
                    i++;
                }
                else if (table)
                {
                    DataNode rows = DataNode.List(new DataNode[] { Cells(line) });
                    for (i += 2; i < lines.Count && lines[i].Contains('|') && lines[i].Trim().Length > 0; i++) rows.Items.Add(Cells(lines[i]));
                    ret.Add(DataNode.Object().With("table", rows));
                }
                else if (bullet.Success)
                {
                    string item = bullet.Groups[1].Value;
                    Match box = Regex.Match(item, @"^\[([ xX])\]\s+(.*)$", RegexOptions.CultureInvariant, LayoutText.Timeout);
                    string kind = box.Success ? "tasks" : "list";
                    DataNode entry = DataNode.Text(box.Success ? (box.Groups[1].Value == " " ? "- " : "x ") + Inline(box.Groups[2].Value) : Inline(item));
                    // Blank lines between the bullets do not start another list.
                    if (ret.Count > 0 && ret[^1].Members[0].Key == kind) ret[^1].Members[0].Value.Items.Add(entry);
                    else ret.Add(DataNode.Object().With(kind, DataNode.List(new DataNode[] { entry })));
                    i++;
                }
                else
                {
                    paragraph.Add(line.Trim());
                    i++;
                }
            }
            End(ret, paragraph);
            return ret;
        }

        private static void End(List<DataNode> blocks, List<string> paragraph)
        {
            if (paragraph.Count > 0) blocks.Add(DataNode.Object().With("free", ResponseText.Sentences(String.Join(" ", paragraph)).Count));
            paragraph.Clear();
        }

        // Bold cells are a matter of taste, such as the word Total.
        private static DataNode Cells(string line)
        {
            string s = line.Trim();
            if (s.StartsWith('|')) s = s.Substring(1);
            if (s.EndsWith('|') && !s.EndsWith("\\|", StringComparison.Ordinal)) s = s.Substring(0, s.Length - 1);
            return DataNode.Texts(Regex.Split(s, @"(?<!\\)\|", RegexOptions.CultureInvariant, LayoutText.Timeout).Select(c => Inline(c).Replace("**", "", StringComparison.Ordinal)));
        }

        // One way to write bold text, and no backslashes before signs.
        private static string Inline(string text)
        {
            string s = Regex.Replace(text.Trim(), @"(?<!\w)__(.+?)__(?!\w)", "**$1**", RegexOptions.CultureInvariant, LayoutText.Timeout);
            return Regex.Replace(s, @"\\([^\w\s])", "$1", RegexOptions.CultureInvariant, LayoutText.Timeout);
        }

        private static CheckResult One(CheckerContext context, string part, string? problem)
        {
            return CheckResults.Make(context.Check, context.Check.Id + "." + part, problem == null, "checker", problem ?? "as asked");
        }
    }
}
