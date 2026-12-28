namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using Waffle.Cases;

    /// <summary>
    /// Reads a review reply into findings and a verdict, from a JSON object or from prose. Thread safe (stateless).
    /// <para>JSON: an object with a findings (issues, defects) list. Each finding is an object with file (path,
    /// filename), line (startLine), endLine and text in any other property, or a string. One fenced block or text
    /// around the object is tolerated.</para>
    /// <para>Prose: each numbered item is a finding; without numbered items each top-level bullet; without a list each
    /// paragraph that names a line, or every paragraph when the verdict rejects. Fenced code is ignored. The first
    /// "file:line", "file, lines 3-5" or "line 3" of a finding is its place. A reply that approves and says, outside its items, that there are no defects has
    /// no findings, whatever it lists.</para>
    /// </summary>
    public static class ReviewReplyParser
    {
        // Every pattern reads a reply in time linear in its length: a path starts only where a word does, runs of white
        // space are bounded, and no two of them can share the same characters more than a fixed number of ways.
        private const string _Path = @"(?<![\w.\-/\\])(?<f>[\w.\-]*(?:[/\\][\w.\-]+)+\.[A-Za-z]\w{0,9}|[\w\-][\w.\-]*\.(?:py|tsx?|jsx?|cs|go|java|rb|php|rs|cpp|hpp|kt|swift|sql|json|ya?ml|toml|md|txt|sh)\b)";
        private const string _Range = @"(?<a>\d{1,8})(?:\s{0,4}(?:-|\u2013|to|through)\s{0,4}L?(?<b>\d{1,8}))?";
        private const RegexOptions _Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);
        private static readonly Regex _PathAndLines = new Regex(_Path + @"[`*_""')\]]{0,9}\s{0,4}(?:#L|:\s{0,4}L?|,?\s{0,4}[(\[]?\s{0,4}(?:at\s{1,4}|on\s{1,4})?(?:lines?|L)\s{0,4}:?\s{0,4})" + _Range + @"(?:\s{0,4}[)\]])?", _Options, _Timeout);
        private static readonly Regex _PathOnly = new Regex(_Path, _Options, _Timeout);
        private static readonly Regex _LinesOnly = new Regex(@"\b(?:lines?|L)\s{0,4}:?\s{0,4}" + _Range + @"\b", _Options, _Timeout);
        private static readonly Regex _LineValue = new Regex(@"^\s*L?" + _Range, _Options, _Timeout);
        private static readonly Regex _Numbered = new Regex(@"^\s{0,3}(?<h>#{1,6}\s+)?(?<o>\*\*|__)?\(?\d{1,3}[.)](?:\*\*|__)?\s+(?<t>\S.*)$", _Options, _Timeout);
        private static readonly Regex _Bullet = new Regex(@"^\s?[-*+\u2022]\s+(?<t>\S.*)$", _Options, _Timeout);
        private static readonly Regex _Heading = new Regex(@"^\s{0,3}(?:#{1,6}\s+(?<t>\S.*)|(?:\*\*|__)(?<t>[^*]+?)(?:\*\*|__):?)\s*$", _Options, _Timeout);
        private static readonly Regex _Fence = new Regex(@"^\s*(?:```|~~~)", _Options, _Timeout);
        private static readonly Regex _FencedBlock = new Regex(@"^[ \t]{0,9}(?:```|~~~)[^\n]*\n(?<c>.*?)\n[ \t]{0,9}(?:```|~~~)", _Options | RegexOptions.Singleline | RegexOptions.Multiline, _Timeout);
        private static readonly Regex _Nothing = new Regex(@"^\W*(?:I\s+)?(?:found\s+|there\s+(?:are|is|were)\s+)?(?:no\s+(?:real\s+|blocking\s+|other\s+|further\s+|new\s+)?(?:defects?|issues?|problems?|findings?|bugs?|concerns?)\b|none\b|nothing\b|n/a\b)", _Options, _Timeout);
        // "No defects" are the words that the prompt asks for. A sentence that leaves something out says it only for a part.
        private static readonly Regex _NoDefects = new Regex(@"\bno\s{1,4}defects?\b", _Options, _Timeout);
        private static readonly Regex _OnlyAPart = new Regex(@"`|\b(?:other|otherwise|else|except|apart|aside|besides|beyond|but|however|though|although|while|that|which|if|unless|not|block\w*|remaining|further)\b", _Options, _Timeout);
        private static readonly string[] _ListNames = new string[] { "findings", "issues", "defects" };
        private static readonly string[] _FileNames = new string[] { "file", "path", "filename" };
        private static readonly string[] _StartNames = new string[] { "line", "startline", "linestart", "lines" };
        private static readonly string[] _EndNames = new string[] { "endline", "lineend" };

        /// <summary>
        /// Read a reply.
        /// </summary>
        /// <param name="text">Reply, or null.</param>
        /// <param name="spec">Review settings. Not null.</param>
        /// <returns>The review. Problem is set, and the review is empty, when the reply is not one.</returns>
        /// <exception cref="ArgumentNullException">Spec is null.</exception>
        /// <exception cref="RegexMatchTimeoutException">The reply takes too long to read.</exception>
        public static ReviewReply Parse(string? text, ReviewSpec spec)
        {
            ArgumentNullException.ThrowIfNull(spec);
            if (String.IsNullOrWhiteSpace(text)) return new ReviewReply { Problem = "empty reply" };
            string t = text.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
            if (spec.Format == ReviewFormatEnum.Prose) return ParseProse(t, spec);
            string problem = "no JSON object";
            foreach (string candidate in JsonCandidates(t))
            {
                ReviewReply? reply = ParseJson(candidate, spec, out string? why);
                if (reply != null) return reply;
                if (why != null) problem = why;
            }
            bool looksLikeJson = t.StartsWith('{') || t.StartsWith('[') || t.StartsWith("```json", StringComparison.OrdinalIgnoreCase);
            if (spec.Format == ReviewFormatEnum.Json || looksLikeJson) return new ReviewReply { Problem = problem };
            return ParseProse(t, spec);
        }

        private static IEnumerable<string> JsonCandidates(string text)
        {
            yield return text;
            foreach (Match m in _FencedBlock.Matches(text)) yield return m.Groups["c"].Value;
            int from = text.IndexOf('{');
            int to = text.LastIndexOf('}');
            if (from >= 0 && to > from) yield return text.Substring(from, to - from + 1);
        }

        private static ReviewReply? ParseJson(string json, ReviewSpec spec, out string? why)
        {
            why = null;
            if (!json.TrimStart().StartsWith('{')) return null;
            try
            {
                using (JsonDocument doc = JsonText.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }))
                {
                    JsonElement? list = null;
                    List<string> verdicts = new List<string>();
                    foreach (JsonProperty p in doc.RootElement.EnumerateObject())
                    {
                        if (list == null && _ListNames.Contains(Plain(p.Name))) list = p.Value;
                        if (String.Equals(Plain(p.Name), Plain(spec.VerdictTag), StringComparison.Ordinal)) verdicts.Add(p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() ?? "" : p.Value.GetRawText());
                    }
                    if (list == null || list.Value.ValueKind != JsonValueKind.Array)
                    {
                        why = "the JSON object has no findings list";
                        return null;
                    }
                    ReviewReply reply = new ReviewReply();
                    foreach (JsonElement e in list.Value.EnumerateArray()) reply.Findings.Add(JsonFinding(e, spec));
                    Judge(reply, verdicts, spec);
                    return reply;
                }
            }
            catch (JsonException)
            {
                why = "malformed JSON";
                return null;
            }
        }

        private static ReviewFinding JsonFinding(JsonElement element, ReviewSpec spec)
        {
            if (element.ValueKind == JsonValueKind.String) return ProseFinding(element.GetString() ?? "", true, spec);
            if (element.ValueKind != JsonValueKind.Object) return new ReviewFinding { Text = element.GetRawText() };
            ReviewFinding f = new ReviewFinding();
            StringBuilder text = new StringBuilder();
            foreach (JsonProperty p in element.EnumerateObject())
            {
                string name = Plain(p.Name);
                if (_FileNames.Contains(name) && p.Value.ValueKind == JsonValueKind.String)
                {
                    string value = p.Value.GetString() ?? "";
                    Match m = _PathAndLines.Match(value);
                    f.File = m.Success ? m.Groups["f"].Value : value.Trim();
                    if (m.Success && f.StartLine == null) SetLines(f, m);
                }
                else if (_StartNames.Contains(name)) ReadLines(p.Value, f);
                else if (_EndNames.Contains(name)) f.EndLine = Whole(p.Value) ?? f.EndLine;
                else if (name == "location" && p.Value.ValueKind == JsonValueKind.String) TakePlace(p.Value.GetString() ?? "", f);
                else if (name == "severity" && p.Value.ValueKind == JsonValueKind.String) f.Blocking = !spec.NonBlockingWords.Any(w => ResponseText.ContainsWord(p.Value.GetString(), w));
                else Collect(p.Value, text);
            }
            if (String.IsNullOrWhiteSpace(f.File)) f.File = null;
            if (f.StartLine != null && f.EndLine < f.StartLine)
            {
                int? start = f.EndLine;
                f.EndLine = f.StartLine;
                f.StartLine = start;
            }
            f.Text = text.ToString().Trim();
            return f;
        }

        private static void Collect(JsonElement element, StringBuilder text)
        {
            if (element.ValueKind == JsonValueKind.String) text.Append(element.GetString()).Append(' ');
            else if (element.ValueKind == JsonValueKind.Array) foreach (JsonElement e in element.EnumerateArray()) Collect(e, text);
            else if (element.ValueKind == JsonValueKind.Object) foreach (JsonProperty p in element.EnumerateObject()) Collect(p.Value, text);
        }

        private static void ReadLines(JsonElement value, ReviewFinding f)
        {
            if (value.ValueKind == JsonValueKind.Array)
            {
                List<int> all = value.EnumerateArray().Select(Whole).Where(n => n != null).Select(n => n!.Value).ToList();
                if (all.Count < 1) return;
                f.StartLine = all.Min();
                f.EndLine = all.Max();
                return;
            }
            if (value.ValueKind == JsonValueKind.String)
            {
                Match m = _LineValue.Match(value.GetString() ?? "");
                if (m.Success) SetLines(f, m);
                return;
            }
            f.StartLine = Whole(value) ?? f.StartLine;
        }

        private static int? Whole(JsonElement value)
        {
            int n;
            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out n)) return n;
            if (value.ValueKind == JsonValueKind.String && Int32.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return n;
            return null;
        }

        private static ReviewReply ParseProse(string text, ReviewSpec spec)
        {
            Regex verdictLine = new Regex(@"^(?:[-*>#]+\s{1,9})?[*_`]*\s{0,9}" + Regex.Escape(spec.VerdictTag.Trim()) + @"\s{0,9}[*_`]*\s{0,9}[:=]\s*(?<v>\S.*)$", _Options, _Timeout);
            ReviewReply reply = new ReviewReply();
            List<string> verdicts = new List<string>();
            List<string> lines = new List<string>();
            foreach (string line in Unfenced(text))
            {
                Match m = verdictLine.Match(line.Trim());
                if (m.Success) verdicts.Add(m.Groups["v"].Value);
                // A null character cannot appear in a match, so it marks where the verdict line ends an item.
                lines.Add(m.Success ? "\0" : line);
            }
            Judge(reply, verdicts, spec);

            bool numbered = lines.Any(l => _Numbered.IsMatch(l));
            StringBuilder? item = null;
            bool itemIsBlock = false;
            bool blank = false;
            bool sectionBlocks = true;
            StringBuilder outside = new StringBuilder();
            List<ReviewFinding> found = new List<ReviewFinding>();
            foreach (string line in lines.Append("\0"))
            {
                Match n = _Numbered.Match(line);
                Match b = numbered ? Match.Empty : _Bullet.Match(line);
                Match h = _Heading.Match(line);
                if (n.Success || b.Success)
                {
                    Close(found, item, sectionBlocks, spec);
                    item = new StringBuilder(n.Success ? n.Groups["t"].Value : b.Groups["t"].Value);
                    // "### 1. Title" and "**1. Title**" are followed by paragraphs that belong to the item.
                    itemIsBlock = n.Success && (n.Groups["h"].Success || (n.Groups["o"].Success && line.TrimEnd().EndsWith(n.Groups["o"].Value, StringComparison.Ordinal)));
                }
                else if (line == "\0")
                {
                    Close(found, item, sectionBlocks, spec);
                    item = null;
                }
                else if (h.Success)
                {
                    Close(found, item, sectionBlocks, spec);
                    item = null;
                    sectionBlocks = !spec.NonBlockingWords.Any(w => ResponseText.ContainsWord(h.Groups["t"].Value, w) || ResponseText.ContainsWord(h.Groups["t"].Value, w + "s"));
                }
                else if (item != null && line.Trim().Length > 0)
                {
                    bool indented = Char.IsWhiteSpace(line[0]);
                    if (blank && !indented && !itemIsBlock)
                    {
                        Close(found, item, sectionBlocks, spec);
                        item = null;
                    }
                    else item.Append('\n').Append(line.Trim());
                }
                if (item == null && line != "\0") outside.Append(line.Trim()).Append(h.Success ? "\n\n" : "\n");
                else outside.Append("\n\n");
                blank = line.Trim().Length == 0;
            }

            // A reply that approves and says that there are no defects reports none: its items tell what was checked. This holds
            // for right and wrong items alike, so on a change with defects such a reply has found nothing.
            if (reply.Approves == true && SaysNoDefects(outside.ToString())) return reply;

            // An approving reply may explain itself in bullets. Only a bullet that names a line is then a finding.
            if (!numbered && reply.Approves == true) found.RemoveAll(f => f.StartLine == null);
            if (found.Count == 0 && !numbered && !lines.Any(l => _Bullet.IsMatch(l)))
            {
                foreach (string paragraph in ResponseText.Paragraphs(String.Join("\n", lines).Replace("\0", "\n\n")))
                {
                    if (_Heading.IsMatch(paragraph) || _Nothing.IsMatch(paragraph)) continue;
                    ReviewFinding f = ProseFinding(paragraph, true, spec);
                    if (f.StartLine != null || reply.Approves == false) found.Add(f);
                }
            }
            reply.Findings = found;
            if (found.Count == 0 && verdicts.Count == 0) reply.Problem = "no findings and no verdict";
            return reply;
        }

        private static bool SaysNoDefects(string text)
        {
            // A sentence may go on in the next line of its paragraph.
            foreach (string paragraph in ResponseText.Paragraphs(text).Where(p => _NoDefects.IsMatch(p)))
                foreach (string sentence in ResponseText.Sentences(paragraph.Replace('\n', ' ')))
                    if (_NoDefects.IsMatch(sentence) && !_OnlyAPart.IsMatch(sentence) && !_PathOnly.IsMatch(sentence)) return true;
            return false;
        }

        private static List<string> Unfenced(string text)
        {
            List<string> lines = ResponseText.Lines(text);
            // A reply that is one fenced block as a whole is read as if the fence were not there.
            if (lines.Count > 2 && _Fence.IsMatch(lines[0]) && _Fence.IsMatch(lines[lines.Count - 1]) && lines.Count(l => _Fence.IsMatch(l)) == 2)
                return lines.GetRange(1, lines.Count - 2);
            List<string> ret = new List<string>();
            bool inside = false;
            foreach (string line in lines)
            {
                if (_Fence.IsMatch(line)) inside = !inside;
                else if (!inside) ret.Add(line);
            }
            return ret;
        }

        private static void Close(List<ReviewFinding> found, StringBuilder? item, bool sectionBlocks, ReviewSpec spec)
        {
            if (item == null) return;
            string text = item.ToString().Trim();
            if (!_Nothing.IsMatch(text)) found.Add(ProseFinding(text, sectionBlocks, spec));
        }

        private static ReviewFinding ProseFinding(string text, bool sectionBlocks, ReviewSpec spec)
        {
            ReviewFinding f = new ReviewFinding();
            string rest = TakePlace(text, f);
            f.Text = rest.Trim();
            string start = f.Text.TrimStart('*', '_', '`', '(', '[', ':', '-', ' ');
            f.Blocking = sectionBlocks && !spec.NonBlockingWords.Any(w => start.StartsWith(w, StringComparison.OrdinalIgnoreCase) && (start.Length == w.Length || !Char.IsLetterOrDigit(start[w.Length])));
            return f;
        }

        private static string TakePlace(string text, ReviewFinding f)
        {
            Match both = _PathAndLines.Match(text);
            if (both.Success)
            {
                f.File = both.Groups["f"].Value;
                SetLines(f, both);
                return text.Remove(both.Index, both.Length);
            }
            Match path = _PathOnly.Match(text);
            if (path.Success)
            {
                f.File = path.Groups["f"].Value;
                text = text.Remove(path.Index, path.Length);
            }
            Match lines = _LinesOnly.Match(text);
            if (lines.Success) SetLines(f, lines);
            return text;
        }

        private static void SetLines(ReviewFinding f, Match m)
        {
            int a = Int32.Parse(m.Groups["a"].Value, NumberStyles.None, CultureInfo.InvariantCulture);
            int b = m.Groups["b"].Success ? Int32.Parse(m.Groups["b"].Value, NumberStyles.None, CultureInfo.InvariantCulture) : a;
            f.StartLine = Math.Min(a, b);
            f.EndLine = Math.Max(a, b);
        }

        private static void Judge(ReviewReply reply, List<string> verdicts, ReviewSpec spec)
        {
            if (verdicts.Count < 1) return;
            reply.Verdict = String.Join(" / ", verdicts.Select(v => v.Trim()));
            List<bool?> sides = verdicts.Select(v => Side(v, spec)).Distinct().ToList();
            if (sides.Count == 1) reply.Approves = sides[0];
        }

        private static bool? Side(string verdict, ReviewSpec spec)
        {
            string v = Token(verdict);
            string? approve = Leading(v, spec.ApproveWords);
            string? reject = Leading(v, spec.RejectWords);
            if (approve == null && reject == null) return null;
            bool approves = reject == null || (approve != null && approve.Length > reject.Length);
            // "APPROVE or REJECT" and "APPROVE / REJECT" choose nothing.
            string rest = v.Substring((approves ? approve! : reject!).Length).TrimStart('_');
            foreach (string joint in new string[] { "OR_", "AND_" })
                if (rest.StartsWith(joint, StringComparison.Ordinal)) rest = rest.Substring(joint.Length);
            if (Leading(rest, approves ? spec.RejectWords : spec.ApproveWords) != null) return null;
            return approves;
        }

        private static string? Leading(string value, List<string> words)
        {
            return words.Select(Token).Where(w => w.Length > 0 && (value == w || value.StartsWith(w + "_", StringComparison.Ordinal))).OrderByDescending(w => w.Length).FirstOrDefault();
        }

        private static string Token(string value)
        {
            return Regex.Replace(value.ToUpperInvariant(), @"[^\p{L}\p{N}]+", "_", RegexOptions.CultureInvariant, _Timeout).Trim('_');
        }

        private static string Plain(string name)
        {
            return new string(name.Where(Char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        }
    }
}
