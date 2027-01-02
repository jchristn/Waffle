namespace Waffle.Generators.Output.Layout
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// Reading of lines and words for the checkers of layouts.
    /// </summary>
    internal static class LayoutText
    {
        internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

        // Lines with something on them, without a code fence around the whole.
        internal static List<string> Lines(string? text)
        {
            List<string> lines = ResponseText.Lines(text).Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToList();
            if (lines.Count > 2 && lines[0].TrimStart().StartsWith("```", StringComparison.Ordinal) && lines[^1].Trim() == "```") lines = lines.Skip(1).Take(lines.Count - 2).ToList();
            return lines;
        }

        // Without bold, italics and code marks.
        internal static string Plain(string line)
        {
            return Regex.Replace(line, @"\*\*|__|`|(?<![\w*])[*_](?=\S)|(?<=\S)[*_](?![\w*])", "", RegexOptions.CultureInvariant, Timeout).Trim();
        }

        // What stands between spaces and holds a letter or a digit, without the punctuation around it.
        internal static List<string> Words(string text)
        {
            return text.Split(new char[] { ' ', '\t', '\u00a0' }, StringSplitOptions.RemoveEmptyEntries).Select(w => Regex.Replace(w, @"^[^\p{L}\p{N}]+|[^\p{L}\p{N}]+$", "", RegexOptions.CultureInvariant, Timeout)).Where(w => w.Length > 0).ToList();
        }

        internal static List<int> Counts(CheckerContext context, string name)
        {
            string? text = null;
            List<int> ret = new List<int>();
            if (context.Check.Args != null && context.Check.Args.TryGetValue(name, out text))
                foreach (string part in text.Split(','))
                {
                    if (!Int32.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out int n)) break;
                    ret.Add(n);
                }
            if (text == null || ret.Count != text.Split(',').Length) throw new GraderException(context.Check.Checker + " check '" + context.Check.Id + "' needs whole numbers, separated by commas, as Args[\"" + name + "\"].");
            return ret;
        }
    }
}
