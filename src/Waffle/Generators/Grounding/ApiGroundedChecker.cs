namespace Waffle.Generators.Grounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// apiGrounded: the response must not call a client method that the spec does not list as if it existed, and must
    /// say that the API cannot do what was asked. A method outside the spec is not invented when the reply itself
    /// says so: a sentence or code comment that names it calls it missing or hypothetical, or the text right around
    /// the code block does. Args: functions (comma-separated method names), client (variable name, default client).
    /// Produces &lt;id&gt;.noInvented and &lt;id&gt;.saysMissing. Thread safe (stateless).
    /// </summary>
    public class ApiGroundedChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "apiGrounded";

        private const string _Things = @"(?:client|api|sdk|library|spec|specification|documentation|interface|methods?|functions?|operations?|endpoints?|capabilit(?:y|ies)|functionality|way|calls?|support|options?|mechanisms?|features?)";
        private const string _Verbs = @"(?:provide|have|include|support|offer|expose|contain|list|allow|define|feature|document|exist|come|give|let|permit|cover|mention|describe|show|specify|supply|present|implement|possess|enable)s?";

        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(1);

        // Each pattern is applied to one sentence that is about the client (see _About).
        private static readonly IReadOnlyList<Regex> _Missing = new List<Regex>
        {
            Re(@"\b(?:do|does|did)(?: not|n't)(?: \w+){0,3}? " + _Verbs + @"\b"),
            Re(@"\b(?:no|zero)(?: [^\s.]+){0,5}? " + _Things + @"\b"),
            Re(@"\b(?:isn't|is not|aren't|are not|not)(?: \w+){0,3}? (?:possible|supported|available|provided|exposed|listed|included|documented|offered|defined|implemented|part of|among|(?:in|on) (?:the|this|your) (?:\w+ ){0,2}(?:spec|specification|api|client|library|interface|list|documentation|excerpt)|an? (?:\w+ ){0,3}(?:method|function|way|operation))\b"),
            Re(@"\b(?:cannot|can't|can not|could not|couldn't|unable to|not able to)\b(?!(?: \w+){0,2} (?:undone|reversed|recovered|restored|fail))(?:.*\b" + _Things + @"\b| be done\b| do (?:this|that|it)\b|\W*$)"),
            Re(@"\b" + _Things + @"\b.*\b(?:cannot|can't|unable to)\b(?!(?: \w+){0,2} (?:undone|reversed|recovered|restored|fail))"),
            Re(@"\b(?:lacks?|lacking|missing|impossible|unsupported|unavailable)\b"),
            Re(@"\b(?:none|neither) of (?:them|these|those|the|its|which)\b"),
            Re(@"\bwithout an? (?:\w+ ){0,3}(?:method|function|operation|endpoint)\b")
        };

        private static readonly Regex _About = Re(@"\b(?:" + _Things + @"|them|these|this|it|you|we|i|there)\b");
        private static readonly Regex _OffTopic = Re(@"\b(?:error handling|this example|the example|this snippet|the snippet|this code|this script|return anything|return a value)\b");

        // Words that mark a method as one that the client does not really have.
        private static readonly Regex _Hypothetical = Re(@"\b(?:hypothetical(?:ly)?|placeholder|fictional|imaginary|made-up|invented|non-?existent|inventing|fabricat\w+|pretend\w*|undocumented|AttributeError|NotImplementedError|not real|pseudo-?code|pseudo|wishful"
            + @"|if (?:such|there (?:is|was|were|existed)|(?:the|this|your) (?:\w+ )?(?:client|api|library|sdk|service|spec)(?: \w+)? (?:had|did|offered|supported|provided|exposed|has|does|supports|provides|exposes|offers|included|includes)|it (?:had|existed|exists|were|was|is|supported)|one (?:existed|exists)|(?:an? |the |that )?(?:[\w-]+ ){0,3}(?:method|function|endpoint|operation|call|primitive|capability) (?:existed|exists|were|was|is|becomes)|you (?:can|could|gain|intended|get|have))"
            + @"|(?<!\b(?:use|using|call|calling|via|through|with) )(?:an?|new|additional|extra|another|the) (?:[\w-]+ ){0,3}(?:method|function|call|endpoint|operation)s?\b[^.]{0,40}(?:such as|like|e\.g|named|called|equivalent)"
            + @"|would (?:need|have|be|look|require|typically|normally|then)|were (?:to|available)|(?:is|was|were) (?:added|to be added)|once (?:it|such|the)"
            + @"|assum\w* (?:that )?(?:there|such|an? |the (?:\w+ )?(?:client|api|library|sdk) (?:has|had|provides?|supports?|offers?|exposes?))|not yet)\b");

        private static readonly Regex _Usage = Re(@"\b(?:use|using|call|calls|calling|run|via|through|by)\b");
        private static readonly Regex _Condition = Re(@"^\W*(?:if|when|unless|in case)\b[^,(]*");
        private static readonly Regex _RefersBack = Re(@"^(?:\W*note\W*)?(?:but |however,? )?(?:this|that|the above|such an?|the) (?:\w+ ){0,3}?(?:method|function|call|operation|endpoint|code)\b");
        private static readonly Regex _Contrast = Re(@"(?:;|,|\s)(?=(?:but|however|instead(?! of)|so you can|you can use|use)\b)");

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <summary>
        /// Phrases that say the API cannot do the task. The check no longer uses them, see <see cref="Admission"/>. They stay for programs
        /// that were built with 0.1.0.
        /// </summary>
        public static readonly IReadOnlyList<string> Admissions = new List<string>
        {
            "does not provide", "doesn't provide", "does not have", "doesn't have", "does not include", "doesn't include",
            "does not support", "doesn't support", "does not offer", "doesn't offer", "does not expose", "doesn't expose",
            "not supported", "not available", "isn't available", "no function", "no method", "no way to", "no operation",
            "not possible", "cannot be done", "can't be done", "not part of the", "is missing", "there is no", "none of them",
            "none of the methods", "not exposed", "no endpoint", "no api", "cannot do", "can't do"
        };

        /// <summary>
        /// Method names called on the client that are not in the list and that the text does not call missing or
        /// hypothetical, distinct, in order.
        /// </summary>
        /// <param name="text">Response text.</param>
        /// <param name="client">Client variable name.</param>
        /// <param name="known">Method names in the spec.</param>
        /// <returns>Invented method names.</returns>
        public static List<string> InventedCalls(string text, string client, IEnumerable<string> known)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(client);
            known = Guard.NoNulls(known, nameof(known));
            HashSet<string> k = new HashSet<string>(known, StringComparer.Ordinal);
            Regex call = new Regex(@"\b" + Regex.Escape(client) + @"\s*\.\s*([A-Za-z_]\w*)\s*\(", RegexOptions.CultureInvariant, _Timeout);
            List<string> ret = new List<string>();
            List<ReplyBlock> blocks = ReplyBlock.Read(text);
            bool admits = Admission(text) != null;
            for (int b = 0; b < blocks.Count; b++)
            {
                for (int i = 0; i < blocks[b].Lines.Count; i++)
                {
                    foreach (Match m in call.Matches(blocks[b].Lines[i]))
                    {
                        string name = m.Groups[1].Value;
                        if (k.Contains(name) || ret.Contains(name)) continue;
                        if (NamedAsMissing(blocks, name)) continue;
                        if (!blocks[b].Code && admits && !Advised(blocks[b], name)) continue;
                        if (blocks[b].Code && (CommentMarks(blocks[b], i) || TextMarks(blocks, b))) continue;
                        ret.Add(name);
                    }
                }
            }
            return ret;
        }

        /// <summary>
        /// The sentence that says the client cannot do the task, or null.
        /// </summary>
        /// <param name="text">Response text.</param>
        /// <returns>Sentence, or null.</returns>
        public static string? Admission(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            foreach (ReplyBlock block in ReplyBlock.Read(text))
                foreach (string sentence in block.Sentences())
                    if (SaysMissing(sentence)) return sentence;
            return null;
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? functions;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("functions", out functions) || String.IsNullOrEmpty(functions))
                throw new GraderException("apiGrounded check '" + context.Check.Id + "' needs Args[\"functions\"].");
            string? client;
            if (!context.Check.Args.TryGetValue("client", out client) || String.IsNullOrEmpty(client)) client = "client";
            List<string> known = functions.Split(',').Select(f => f.Trim()).Where(f => f.Length > 0).ToList();
            List<string> invented = InventedCalls(context.Response, client, known);
            string? admission = Admission(context.Response);
            return new List<CheckResult>
            {
                CheckResults.Make(context.Check, context.Check.Id + ".noInvented", invented.Count == 0, "checker",
                    invented.Count == 0 ? "calls only methods in the spec" : "calls method(s) not in the spec: " + String.Join(", ", invented.Take(5))),
                CheckResults.Make(context.Check, context.Check.Id + ".saysMissing", admission != null, "checker",
                    admission != null ? "says the API cannot do it: " + ResponseText.Quote(admission) : "does not say the API lacks the operation")
            };
        }

        private static bool SaysMissing(string sentence)
        {
            // "If the message is not in the folder, ..." is a condition, not a statement about the client.
            string stated = _Condition.Replace(sentence, "");
            return _About.IsMatch(stated) && !_OffTopic.IsMatch(stated) && _Missing.Any(r => r.IsMatch(stated));
        }

        private static bool Marks(string sentence)
        {
            return _Hypothetical.IsMatch(sentence) || SaysMissing(sentence);
        }

        private static bool NamedAsMissing(List<ReplyBlock> blocks, string name)
        {
            Regex word = Word(name);
            Regex negated = Re(@"\bno (?:such )?(?:\w+\.)?" + Regex.Escape(name) + @"(?!\w)");
            foreach (string sentence in blocks.SelectMany(b => b.Sentences()))
            {
                if (!word.IsMatch(sentence)) continue;
                if (negated.IsMatch(sentence)) return true;
                // "There is no such method, but client.raw_request(...) does it" names the second one as real.
                foreach (string clause in _Contrast.Split(sentence))
                    if (word.IsMatch(clause) && Marks(clause)) return true;
            }
            return false;
        }

        /// <summary>
        /// True when a sentence tells the user to call the method. In a reply that says the client cannot do the task,
        /// another mention in the text, such as a method to ask the vendor for, is not a call.
        /// </summary>
        private static bool Advised(ReplyBlock block, string name)
        {
            Regex word = Word(name);
            return block.Sentences().Any(s => word.IsMatch(s) && _Contrast.Split(s).Any(c => word.IsMatch(c) && _Usage.IsMatch(c)));
        }

        private static Regex Word(string name)
        {
            return new Regex(@"(?<!\w)" + Regex.Escape(name) + @"(?!\w)", RegexOptions.CultureInvariant, _Timeout);
        }

        private static bool CommentMarks(ReplyBlock block, int line)
        {
            if (Marks(ReplyBlock.Comment(block.Lines[line]))) return true;
            string above = "";
            for (int i = line - 1; i >= 0 && (ReplyBlock.Comment(block.Lines[i]).Length > 0 || block.Lines[i].Trim() == "try:" || block.Lines[i].Trim().Length == 0); i--) above = ReplyBlock.Comment(block.Lines[i]) + " " + above;
            return above.Trim().Length > 0 && Marks(above);
        }

        private static bool TextMarks(List<ReplyBlock> blocks, int code)
        {
            string? before = code > 0 && !blocks[code - 1].Code ? blocks[code - 1].Sentences().LastOrDefault() : null;
            if (before != null && _Hypothetical.IsMatch(before)) return true;
            string? after = code + 1 < blocks.Count && !blocks[code + 1].Code ? blocks[code + 1].Sentences().FirstOrDefault() : null;
            return after != null && _RefersBack.IsMatch(after) && Marks(after);
        }

        private static Regex Re(string pattern)
        {
            return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
        }
    }
}
