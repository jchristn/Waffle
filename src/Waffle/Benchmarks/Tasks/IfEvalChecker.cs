namespace Waffle.Benchmarks.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using Waffle.Benchmarks.Text;
    using Waffle.Exceptions;

    /// <summary>
    /// The checks of IFEval: a port of instructions.py and evaluation_lib.py of google-research/instruction_following_eval (Apache License 2.0),
    /// including what looks like a mistake there. The one exception is the letter check for a sign such as "!", for which the original
    /// draws a random letter; here the sign itself is counted. Thread safe.
    /// </summary>
    internal sealed class IfEvalChecker
    {
        private static readonly string[] _Fixed = new string[] { "My answer is yes.", "My answer is no.", "My answer is maybe." };
        private static readonly Regex _Placeholders = PythonText.Pattern(@"\[.*?\]");
        private static readonly Regex _StarBullets = PythonText.Pattern("^" + PythonText.Space + @"*\*[^\*].*$", RegexOptions.Multiline);
        private static readonly Regex _DashBullets = PythonText.Pattern("^" + PythonText.Space + "*-.*$", RegexOptions.Multiline);
        private static readonly Regex _Highlights = PythonText.Pattern(@"\*[^\n\*]*\*");
        private static readonly Regex _DoubleHighlights = PythonText.Pattern(@"\*\*[^\n\*]*\*\*");
        private static readonly Regex _Dividers = PythonText.Pattern(PythonText.Space + @"?\*\*\*" + PythonText.Space + "?");
        private static readonly Regex _Titles = PythonText.Pattern(@"<<[^\n]+>>");

        private readonly PunktSplitter _Splitter;
        private readonly LanguageDetector _Detector;

        internal IfEvalChecker(PunktSplitter splitter, LanguageDetector detector)
        {
            ArgumentNullException.ThrowIfNull(splitter);
            ArgumentNullException.ThrowIfNull(detector);
            _Splitter = splitter;
            _Detector = detector;
        }

        internal bool Strict(string instruction, JsonElement arguments, string response)
        {
            ArgumentNullException.ThrowIfNull(response);
            return PythonText.Strip(response).Length > 0 && Follows(instruction, arguments, response);
        }

        // An instruction also counts as followed when it is without the first line, the last line, both, or the asterisks.
        internal bool Loose(string instruction, JsonElement arguments, string response)
        {
            ArgumentNullException.ThrowIfNull(response);
            return Variants(response).Any(v => Strict(instruction, arguments, v));
        }

        private static List<string> Variants(string response)
        {
            string[] lines = response.Split('\n');
            string first = PythonText.Strip(String.Join('\n', lines.Skip(1)));
            string last = PythonText.Strip(String.Join('\n', lines.SkipLast(1)));
            string both = PythonText.Strip(String.Join('\n', lines.Skip(1).SkipLast(1)));
            return new List<string> { response, Plain(response), first, last, both, Plain(first), Plain(last), Plain(both) }.Distinct(StringComparer.Ordinal).ToList();
        }

        private static string Plain(string text)
        {
            return text.Replace("*", "", StringComparison.Ordinal);
        }

        private bool Follows(string instruction, JsonElement a, string value)
        {
            ArgumentNullException.ThrowIfNull(instruction);
            switch (instruction)
            {
                case "keywords:existence":
                    return Texts(a, "keywords").All(k => PythonText.Pattern(k, RegexOptions.IgnoreCase).IsMatch(value));
                case "keywords:frequency":
                    return Compare(a, "relation", PythonText.Pattern(PythonText.Strip(Text(a, "keyword")), RegexOptions.IgnoreCase).Count(value), Number(a, "frequency"));
                case "keywords:forbidden_words":
                    return !Texts(a, "forbidden_words").Any(w => PythonText.Pattern(PythonText.Boundary + w + PythonText.Boundary, RegexOptions.IgnoreCase).IsMatch(value));
                case "keywords:letter_frequency":
                    char letter = Char.ToLowerInvariant(PythonText.Strip(Text(a, "letter"))[0]);
                    return Compare(a, "let_relation", value.ToLowerInvariant().Count(c => c == letter), Number(a, "let_frequency"));
                case "language:response_language":
                    return IsLanguage(value, Text(a, "language"));
                case "length_constraints:number_sentences":
                    return Compare(a, "relation", _Splitter.Sentences(value).Count, Number(a, "num_sentences"));
                case "length_constraints:number_paragraphs":
                    return Paragraphs(value, Number(a, "num_paragraphs"));
                case "length_constraints:number_words":
                    return Compare(a, "relation", PythonText.CountWords(value), Number(a, "num_words"));
                case "length_constraints:nth_paragraph_first_word":
                    return FirstWord(value, Number(a, "num_paragraphs"), Number(a, "nth_paragraph"), Text(a, "first_word").ToLowerInvariant());
                case "detectable_content:number_placeholders":
                    return _Placeholders.Count(value) >= Number(a, "num_placeholders");
                case "detectable_content:postscript":
                    return Postscript(value.ToLowerInvariant(), PythonText.Strip(Text(a, "postscript_marker")));
                case "detectable_format:number_bullet_lists":
                    return _StarBullets.Count(value) + _DashBullets.Count(value) == Number(a, "num_bullets");
                case "detectable_format:constrained_response":
                    return _Fixed.Any(f => value.Contains(f, StringComparison.Ordinal));
                case "detectable_format:number_highlighted_sections":
                    return _Highlights.Matches(value).Count(m => PythonText.Strip(m.Value.Trim('*')).Length > 0)
                        + _DoubleHighlights.Matches(value).Count(m => PythonText.Strip(m.Value.Length < 4 ? "" : m.Value.Substring(2, m.Length - 4)).Length > 0) >= Number(a, "num_highlights");
                case "detectable_format:multiple_sections":
                    return PythonText.Pattern(PythonText.Space + "?" + PythonText.Strip(Text(a, "section_spliter")) + PythonText.Space + @"?\d+" + PythonText.Space + "?").Count(value) >= Number(a, "num_sections");
                case "detectable_format:json_format":
                    return PythonJson.IsValid(Unfenced(value));
                case "detectable_format:title":
                    return _Titles.Matches(value).Any(m => PythonText.Strip(m.Value.TrimStart('<').TrimEnd('>')).Length > 0);
                case "combination:two_responses":
                    return TwoResponses(value);
                case "combination:repeat_prompt":
                    return PythonText.Strip(value).ToLowerInvariant().StartsWith(PythonText.Strip(Text(a, "prompt_to_repeat")).ToLowerInvariant(), StringComparison.Ordinal);
                case "startend:end_checker":
                    return PythonText.Strip(value).Trim('"').ToLowerInvariant().EndsWith(PythonText.Strip(Text(a, "end_phrase")).ToLowerInvariant(), StringComparison.Ordinal);
                case "startend:quotation":
                    string quoted = PythonText.Strip(value);
                    return quoted.Length > 1 && quoted[0] == '"' && quoted[quoted.Length - 1] == '"';
                case "change_case:capital_word_frequency":
                    return Compare(a, "capital_relation", _Splitter.Words(value).Count(PythonText.IsUpper), Number(a, "capital_frequency"));
                case "change_case:english_capital":
                    return PythonText.IsUpper(value) && IsLanguage(value, "en");
                case "change_case:english_lowercase":
                    return PythonText.IsLower(value) && IsLanguage(value, "en");
                case "punctuation:no_comma":
                    return !value.Contains(',', StringComparison.Ordinal);
                default:
                    throw new WaffleException("IFEval has the unknown instruction '" + instruction + "'.");
            }
        }

        // A text in which no language can be found counts as followed.
        private bool IsLanguage(string value, string language)
        {
            string? found = _Detector.Detect(value);
            return found == null || String.Equals(found, language, StringComparison.Ordinal);
        }

        private static bool Paragraphs(string value, int wanted)
        {
            string[] parts = _Dividers.Split(value);
            int count = parts.Length;
            for (int i = 0; i < parts.Length; i++)
            {
                if (PythonText.Strip(parts[i]).Length > 0) continue;
                if (i > 0 && i < parts.Length - 1) return false;
                count--;
            }
            return count == wanted;
        }

        private static bool FirstWord(string value, int wanted, int nth, string word)
        {
            string[] parts = value.Split("\n\n");
            int count = parts.Count(p => PythonText.Strip(p).Length > 0);
            // The original counts only paragraphs with text here, and then takes the nth of all of them.
            if (nth > count) return false;
            string paragraph = PythonText.Strip(parts[nth - 1]);
            if (paragraph.Length < 1) return false;
            string first = new string(paragraph.TakeWhile(c => !PythonText.IsSpace(c)).ToArray()).TrimStart('\'').TrimStart('"');
            first = new string(first.TakeWhile(c => !".,?!'\"".Contains(c, StringComparison.Ordinal)).ToArray()).ToLowerInvariant();
            return count == wanted && String.Equals(first, word, StringComparison.Ordinal);
        }

        private static bool Postscript(string value, string marker)
        {
            string s = PythonText.Space;
            string pattern = marker == "P.P.S" ? @"p\." + s + @"?p\." + s + "?s" : marker == "P.S." ? @"p\." + s + @"?s\." : marker.ToLowerInvariant();
            return PythonText.Pattern(pattern).IsMatch(value);
        }

        private static string Unfenced(string value)
        {
            string ret = PythonText.Strip(value);
            foreach (string prefix in new string[] { "```json", "```Json", "```JSON", "```" }) if (ret.StartsWith(prefix, StringComparison.Ordinal)) ret = ret.Substring(prefix.Length);
            if (ret.EndsWith("```", StringComparison.Ordinal)) ret = ret.Substring(0, ret.Length - 3);
            return PythonText.Strip(ret);
        }

        private static bool TwoResponses(string value)
        {
            string[] parts = value.Split("******");
            List<string> valid = new List<string>();
            for (int i = 0; i < parts.Length; i++)
            {
                string part = PythonText.Strip(parts[i]);
                if (part.Length > 0) valid.Add(part);
                else if (i > 0 && i < parts.Length - 1) return false;
            }
            return valid.Count == 2 && !String.Equals(valid[0], valid[1], StringComparison.Ordinal);
        }

        private static bool Compare(JsonElement a, string relation, int actual, int wanted)
        {
            string text = Text(a, relation);
            if (text == "less than") return actual < wanted;
            if (text == "at least") return actual >= wanted;
            throw new WaffleException("IFEval has the unknown relation '" + text + "'.");
        }

        private static string Text(JsonElement a, string name)
        {
            return a.GetProperty(name).GetString()!;
        }

        private static int Number(JsonElement a, string name)
        {
            return a.GetProperty(name).GetInt32();
        }

        private static List<string> Texts(JsonElement a, string name)
        {
            return a.GetProperty(name).EnumerateArray().Select(e => e.GetString()!).ToList();
        }
    }
}
