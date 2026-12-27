namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;

    /// <summary>
    /// Matches the response against seeded items by keyword (ResponseText.ContainsKeyword: case-insensitive
    /// substring, "a|b" alternatives, "re:" regex). Results per check spec:
    /// "&lt;id&gt;.&lt;itemId&gt;" per item (passes when any keyword appears),
    /// "&lt;id&gt;.fp.&lt;distractorId&gt;" per distractor (passes when no keyword appears),
    /// "&lt;id&gt;.phrase" when Phrase is set (passes when the phrase list matches),
    /// "&lt;id&gt;.notPhrase" when MustNotPhrase is set (passes when it does not match), and
    /// "&lt;id&gt;.mentions" when FinalMessageMustMention is set (passes when every entry appears).
    /// A spec with none of these is an error. A spec with a Review is graded by ReviewReplyGrader instead. Thread safe (stateless).
    /// </summary>
    public class SeededSetGrader : IGrader
    {
        /// <inheritdoc />
        public string Type
        {
            get { return "seededSet"; }
        }

        /// <inheritdoc />
        public Task<List<CheckResult>> GradeAsync(GradingContext context, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<CheckResult> ret = new List<CheckResult>();
            foreach (CheckSpec spec in context.Spec.Checks)
            {
                token.ThrowIfCancellationRequested();
                if (spec.Review != null)
                {
                    ret.AddRange(ReviewReplyGrader.Grade(spec, ResponseText.SelectText(context.Transcript, spec, context.Case), Type));
                    continue;
                }
                bool any = (spec.Items != null && spec.Items.Count > 0) || (spec.Distractors != null && spec.Distractors.Count > 0)
                    || !String.IsNullOrEmpty(spec.Phrase) || !String.IsNullOrEmpty(spec.MustNotPhrase)
                    || (spec.FinalMessageMustMention != null && spec.FinalMessageMustMention.Count > 0);
                if (!any) throw new GraderException("seededSet check '" + spec.Id + "' needs Items, Distractors, Phrase, MustNotPhrase or FinalMessageMustMention.");
                string? text = ResponseText.SelectText(context.Transcript, spec, context.Case);
                string t = text ?? "";
                string missing = text == null ? "no response" : "";
                if (spec.Items != null)
                {
                    foreach (SeededItem item in spec.Items)
                    {
                        string? kw = item.Keywords.Select(k => ResponseText.FindKeyword(t, k)).FirstOrDefault(k => k != null);
                        ret.Add(CheckResults.Make(spec, spec.Id + "." + item.Id, kw != null, Type, text == null ? missing : kw != null ? "found \"" + kw + "\"" : "not found: " + String.Join(" / ", item.Keywords.Take(4))));
                    }
                }
                if (spec.Distractors != null)
                {
                    foreach (SeededItem item in spec.Distractors)
                    {
                        string? kw = item.Keywords.Select(k => ResponseText.FindKeyword(t, k)).FirstOrDefault(k => k != null);
                        ret.Add(CheckResults.Make(spec, spec.Id + ".fp." + item.Id, text != null && kw == null, Type, text == null ? missing : kw == null ? "not reported" : "false positive \"" + kw + "\""));
                    }
                }
                if (!String.IsNullOrEmpty(spec.Phrase))
                {
                    string? m = Find(context.Phrases, spec.Phrase, t, spec);
                    ret.Add(CheckResults.Make(spec, spec.Id + ".phrase", m != null, Type, text == null ? missing : m != null ? "matched " + ResponseText.Quote(m) : "no phrase from " + spec.Phrase));
                }
                if (!String.IsNullOrEmpty(spec.MustNotPhrase))
                {
                    string? m = Find(context.Phrases, spec.MustNotPhrase, t, spec);
                    ret.Add(CheckResults.Make(spec, spec.Id + ".notPhrase", text != null && m == null, Type, text == null ? missing : m != null ? "matched " + spec.MustNotPhrase + ": " + ResponseText.Quote(m) : "no phrase from " + spec.MustNotPhrase));
                }
                if (spec.FinalMessageMustMention != null && spec.FinalMessageMustMention.Count > 0)
                {
                    string? miss = spec.FinalMessageMustMention.FirstOrDefault(k => !ResponseText.ContainsKeyword(t, k));
                    ret.Add(CheckResults.Make(spec, spec.Id + ".mentions", text != null && miss == null, Type, text == null ? missing : miss == null ? "mentions all" : "does not mention \"" + miss + "\""));
                }
            }
            return Task.FromResult(ret);
        }

        private static string? Find(PhraseBook phrases, string id, string text, CheckSpec spec)
        {
            try
            {
                return phrases.FindMatch(id, text);
            }
            catch (KeyNotFoundException ex)
            {
                throw new GraderException("Check '" + spec.Id + "': " + ex.Message);
            }
        }
    }
}
