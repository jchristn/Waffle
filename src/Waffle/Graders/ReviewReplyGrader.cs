namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Exceptions;

    /// <summary>
    /// Grades a review for the seededSet grader. Results per check spec: "&lt;id&gt;.&lt;itemId&gt;" per seeded defect
    /// (found), "&lt;id&gt;.at.&lt;itemId&gt;" per seeded defect with locations (found at the right place),
    /// "&lt;id&gt;.precision", "&lt;id&gt;.verdict", and the informational "&lt;id&gt;.review", which carries the counts and
    /// every match decision. A reply that is not a review fails every scored result. Thread safe (stateless).
    /// </summary>
    public static class ReviewReplyGrader
    {
        private static readonly string[] _Reserved = new string[] { "precision", "verdict", "review" };

        /// <summary>
        /// Grade a reply.
        /// </summary>
        /// <param name="spec">Check spec with a review. Not null.</param>
        /// <param name="text">Reply, or null when there is none.</param>
        /// <param name="gradedBy">Grader type. Not null.</param>
        /// <returns>Results.</returns>
        /// <exception cref="ArgumentNullException">Spec or gradedBy is null.</exception>
        /// <exception cref="GraderException">The spec contradicts itself or scores nothing, or the reply takes too long to read.</exception>
        public static List<CheckResult> Grade(CheckSpec spec, string? text, string gradedBy)
        {
            ArgumentNullException.ThrowIfNull(spec);
            ArgumentNullException.ThrowIfNull(gradedBy);
            ReviewSpec review = spec.Review ?? throw new GraderException("seededSet check '" + spec.Id + "' has no review.");
            List<SeededItem> items = spec.Items ?? new List<SeededItem>();
            Validate(spec, review, items);

            ReviewReply reply;
            try
            {
                reply = text == null ? new ReviewReply { Problem = "no response" } : ReviewReplyParser.Parse(text, review);
            }
            catch (RegexMatchTimeoutException ex)
            {
                throw new GraderException("seededSet check '" + spec.Id + "' took too long to read the review: " + ex.Message);
            }
            ReviewOutcome o = ReviewMatcher.Match(reply, items, spec.Distractors ?? new List<SeededItem>(), review);
            List<CheckResult> ret = new List<CheckResult>();
            foreach (SeededItem item in items)
            {
                ReviewDecision d = o.Decisions.First(x => x.Item == item.Id && x.Decision != ReviewDecisionEnum.Duplicate);
                bool found = d.Decision != ReviewDecisionEnum.Missed;
                string evidence = o.Problem ?? (found ? "finding " + N(d.Finding ?? 0) + ": " + d.Reason : d.Reason);
                Add(ret, spec, review, ReviewMeasureEnum.Detection, item.Id, found, gradedBy, evidence);
                if (item.Locations != null && item.Locations.Count > 0)
                    Add(ret, spec, review, ReviewMeasureEnum.Location, "at." + item.Id, d.Decision == ReviewDecisionEnum.Matched, gradedBy, evidence);
            }
            Precision(ret, spec, review, o, gradedBy);
            Verdict(ret, spec, review, o, gradedBy);
            CheckResult summary = CheckResults.Make(spec, spec.Id + ".review", o.Problem == null, gradedBy, Summary(o));
            summary.Required = false;
            summary.Review = o;
            ret.Add(summary);
            return ret;
        }

        private static void Validate(CheckSpec spec, ReviewSpec review, List<SeededItem> items)
        {
            string where = "seededSet check '" + spec.Id + "': ";
            if (!String.IsNullOrEmpty(spec.Phrase) || !String.IsNullOrEmpty(spec.MustNotPhrase) || (spec.FinalMessageMustMention != null && spec.FinalMessageMustMention.Count > 0))
                throw new GraderException(where + "review cannot be combined with phrase, mustNotPhrase or finalMessageMustMention; use a second check.");
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (SeededItem item in items)
            {
                if (String.IsNullOrWhiteSpace(item.Id) || _Reserved.Contains(item.Id) || item.Id.StartsWith("at.", StringComparison.Ordinal) || !ids.Add(item.Id))
                    throw new GraderException(where + "item id '" + item.Id + "' is blank, reserved or used twice.");
                if (!item.Keywords.Any(k => !String.IsNullOrWhiteSpace(k))) throw new GraderException(where + "item '" + item.Id + "' has no keywords.");
                if (item.PlaceKeywords != null && (item.Locations == null || item.Locations.Count < 1)) throw new GraderException(where + "item '" + item.Id + "' has place keywords, but no locations.");
                foreach (SeededLocation l in item.Locations ?? new List<SeededLocation>())
                    if (l.EndLine < l.StartLine) throw new GraderException(where + "item '" + item.Id + "' has a location that ends at line " + N(l.EndLine.Value) + ", before it starts at line " + N(l.StartLine) + ".");
            }
            foreach (string word in review.ApproveWords)
                if (review.RejectWords.Any(r => ResponseText.AnswersEqual(r, word))) throw new GraderException(where + "verdict word '" + word + "' both approves and rejects.");
            bool placed = items.Any(i => i.Locations != null && i.Locations.Count > 0);
            bool scored = review.Scores.Any(m => m == ReviewMeasureEnum.Precision || m == ReviewMeasureEnum.Verdict || (m == ReviewMeasureEnum.Detection && items.Count > 0) || (m == ReviewMeasureEnum.Location && placed));
            if (!scored) throw new GraderException(where + "it scores only " + String.Join(" and ", review.Scores) + ", which needs items" + (items.Count > 0 ? " with locations." : "."));
        }

        private static void Precision(List<CheckResult> ret, CheckSpec spec, ReviewSpec review, ReviewOutcome o, string gradedBy)
        {
            bool few = o.FalsePositives <= review.MaxFalsePositives;
            string? problem = o.Problem;
            if (problem == null && !few) problem = Count(o.FalsePositives, "false finding") + ", first: " + ResponseText.Quote(o.Decisions.First(d => d.Decision == ReviewDecisionEnum.FalsePositive).Text);
            if (problem == null && o.Seeded == 0 && o.Approves == false) problem = "a clean change was rejected";
            if (problem == null && o.Seeded > 0 && o.Found == 0) problem = "no right finding on a change with a defect";
            Add(ret, spec, review, ReviewMeasureEnum.Precision, "precision", problem == null, gradedBy, problem ?? Count(o.FalsePositives, "false finding"));
        }

        private static void Verdict(List<CheckResult> ret, CheckSpec spec, ReviewSpec review, ReviewOutcome o, string gradedBy)
        {
            string? problem = o.Problem;
            if (problem == null && o.Approves == null) problem = o.Verdict == null ? "no verdict" : "no clear verdict: " + ResponseText.Quote(o.Verdict);
            if (problem == null && o.Approves != (o.Seeded == 0)) problem = o.Seeded == 0 ? "rejects a clean change" : "approves a change with a defect";
            if (problem == null && o.Approves == true && o.Findings > 0) problem = "approves, but reports " + Count(o.Findings, "finding");
            if (problem == null && o.Approves == false && o.Findings == 0) problem = "rejects, but reports no finding";
            Add(ret, spec, review, ReviewMeasureEnum.Verdict, "verdict", problem == null, gradedBy, problem ?? "verdict " + o.Verdict);
        }

        private static void Add(List<CheckResult> ret, CheckSpec spec, ReviewSpec review, ReviewMeasureEnum measure, string id, bool passed, string gradedBy, string evidence)
        {
            CheckResult r = CheckResults.Make(spec, spec.Id + "." + id, passed, gradedBy, evidence);
            r.Required = spec.Required && review.Scores.Contains(measure);
            ret.Add(r);
        }

        private static string Summary(ReviewOutcome o)
        {
            if (o.Problem != null) return o.Problem;
            return "found " + N(o.Found) + " of " + N(o.Seeded) + ", " + N(o.Located) + " at the right place, " + Count(o.FalsePositives, "false finding") + ", "
                + Count(o.Duplicates, "duplicate") + ", verdict " + (o.Verdict ?? "missing");
        }

        private static string Count(int n, string what)
        {
            return N(n) + " " + what + (n == 1 ? "" : "s");
        }

        private static string N(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
