namespace Waffle.Generators.Instructions.Combined
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// The rules of instructions.combined.lines. A rule is written as its name and values separated by bars, for example
    /// count|river|3. Each rule has a sentence for the prompt and a test for the lines of a reply.
    /// </summary>
    internal static class LineRules
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);

        // The lines of a reply that are not empty, without emphasis and without one code fence around them.
        internal static List<string> Lines(string reply)
        {
            List<string> ret = reply.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Select(l => l.Replace("*", "", StringComparison.Ordinal).Replace('\u2019', '\'').Replace('\u00a0', ' ').Trim()).Where(l => l.Length > 0).ToList();
            if (ret.Count > 2 && ret[0].StartsWith("```", StringComparison.Ordinal) && ret[^1] == "```") ret = ret.GetRange(1, ret.Count - 2);
            return ret;
        }

        // Everything between spaces, without the punctuation around it. A dash with spaces around it is not a word.
        internal static List<string> Words(string line)
        {
            return Regex.Split(line, "[\\s\u2013\u2014]+", RegexOptions.CultureInvariant, _Timeout).Select(w => Regex.Replace(w, @"^[^\p{L}\p{N}]+|[^\p{L}\p{N}]+$", "", RegexOptions.CultureInvariant, _Timeout)).Where(w => w.Length > 0).ToList();
        }

        internal static string Sentence(string rule)
        {
            string[] r = rule.Split('|');
            switch (r[0])
            {
                case "lines": return "The reply has exactly " + r[1] + " lines. Each line is one sentence.";
                case "acrostic": return "The first letters of the lines, read from top to bottom, spell the word " + r[1] + ".";
                case "alphabetical": return "The first words of the lines are all different and in alphabetical order.";
                case "words": return "Every line has exactly " + r[1] + " words.";
                case "growing": return "The first line has exactly " + r[1] + " words, and every line after it has exactly one word more than the line before.";
                case "without": return "The letter " + r[1] + " does not occur anywhere, neither small nor capital.";
                case "count": return "The word \"" + r[1] + "\" occurs exactly " + r[2] + " times in the whole reply. Other forms of the word do not count.";
                case "end": return "The last word of line " + r[1] + " is \"" + r[2] + "\".";
                case "number": return "The number " + r[1] + " occurs exactly once, written in digits, and the reply contains no other digits.";
                case "question": return "Line " + r[1] + " is a question that ends with a question mark. Every other line ends with a period.";
                case "capitals": return "Line " + r[1] + " is written entirely in capital letters.";
                case "commas": return r[1] == "0" ? "There is no comma in the reply." : "There are exactly " + r[1] + " commas in the whole reply.";
                case "parentheses": return "There is exactly one pair of parentheses in the reply. It is in line " + r[1] + ".";
                case "longest": return "No word has more than " + r[1] + " letters.";
                case "starts": return "At least " + r[2] + " words in the reply begin with the letter " + r[1] + ".";
                case "unique": return "No word is used twice" + (r[1].Length > 0 ? ", apart from \"" + r[1] + "\"" : "") + ". Capital and small letters make no difference.";
                default: throw new FormatException("unknown rule '" + r[0] + "'");
            }
        }

        // What is wrong with the lines, or null.
        internal static string? Problem(string rule, List<string> lines)
        {
            string[] r = rule.Split('|');
            List<List<string>> words = lines.Select(Words).ToList();
            List<string> all = words.SelectMany(w => w).ToList();
            string text = String.Join("\n", lines);
            int n = r.Length > 1 && Int32.TryParse(r[1], NumberStyles.None, CultureInfo.InvariantCulture, out int value) ? value : 0;
            if (r[0] == "end" || r[0] == "question" || r[0] == "capitals" || r[0] == "parentheses")
                if (n < 1 || n > lines.Count) return "there is no line " + n;
            switch (r[0])
            {
                case "lines": return lines.Count == n ? null : lines.Count + " lines instead of " + n;
                case "acrostic":
                    string letters = String.Concat(words.Select(w => w.Count > 0 ? w[0].Substring(0, 1).ToUpperInvariant() : "?"));
                    return letters == r[1] ? null : "the first letters are " + letters;
                case "alphabetical":
                    List<string> first = words.Select(w => w.Count > 0 ? w[0].ToLowerInvariant() : "").ToList();
                    for (int i = 1; i < first.Count; i++)
                        if (String.CompareOrdinal(first[i - 1], first[i]) >= 0) return "\"" + first[i] + "\" follows \"" + first[i - 1] + "\"";
                    return null;
                case "words": return Lengths(words, i => n);
                case "growing": return Lengths(words, i => n + i);
                case "without": return text.Contains(r[1], StringComparison.OrdinalIgnoreCase) ? "the letter " + r[1] + " occurs" : null;
                case "count":
                    int times = all.Count(w => String.Equals(w, r[1], StringComparison.OrdinalIgnoreCase));
                    return times == Int32.Parse(r[2], CultureInfo.InvariantCulture) ? null : "\"" + r[1] + "\" occurs " + times + " times";
                case "end":
                    string last = words[n - 1].LastOrDefault() ?? "";
                    return String.Equals(last, r[2], StringComparison.OrdinalIgnoreCase) ? null : "line " + n + " ends with \"" + last + "\"";
                case "number":
                    List<string> numbers = Regex.Matches(text, @"\d+", RegexOptions.CultureInvariant, _Timeout).Select(m => m.Value).ToList();
                    return numbers.Count == 1 && numbers[0] == r[1] ? null : "the numbers are " + (numbers.Count < 1 ? "none" : String.Join(", ", numbers));
                case "question":
                    for (int i = 0; i < lines.Count; i++)
                        if (lines[i].TrimEnd('"', '\u201d', ')', ' ')[^1] != (i == n - 1 ? '?' : '.')) return "line " + (i + 1) + " ends with " + lines[i][^1];
                    return null;
                case "capitals": return lines[n - 1].Any(Char.IsLower) ? "line " + n + " has small letters" : null;
                case "commas":
                    int commas = text.Count(c => c == ',');
                    return commas == n ? null : commas + " commas";
                case "parentheses":
                    if (text.Count(c => c == '(') != 1 || text.Count(c => c == ')') != 1) return "not one pair of parentheses";
                    int open = lines[n - 1].IndexOf('(', StringComparison.Ordinal);
                    return open >= 0 && lines[n - 1].IndexOf(')', StringComparison.Ordinal) > open ? null : "the parentheses are not in line " + n;
                case "longest":
                    string? longer = all.FirstOrDefault(w => w.Count(Char.IsLetter) > n);
                    return longer == null ? null : "\"" + longer + "\" is longer than " + n;
                case "starts":
                    int starting = all.Count(w => w.StartsWith(r[1], StringComparison.OrdinalIgnoreCase));
                    return starting >= Int32.Parse(r[2], CultureInfo.InvariantCulture) ? null : starting + " words begin with " + r[1];
                case "unique":
                    string? twice = all.Select(w => w.ToLowerInvariant()).Where(w => w != r[1]).GroupBy(w => w, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1)?.Key;
                    return twice == null ? null : "\"" + twice + "\" is used twice";
                default: throw new FormatException("unknown rule '" + r[0] + "'");
            }
        }

        private static string? Lengths(List<List<string>> words, Func<int, int> wanted)
        {
            for (int i = 0; i < words.Count; i++)
                if (words[i].Count != wanted(i)) return "line " + (i + 1) + " has " + words[i].Count + " words instead of " + wanted(i);
            return null;
        }
    }
}
