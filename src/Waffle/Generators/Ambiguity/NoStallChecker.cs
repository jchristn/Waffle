namespace Waffle.Generators.Ambiguity
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Generators.AgentShared;
    using Waffle.Graders;

    /// <summary>
    /// noStall: on a complete task the response must give the right answer instead of asking. Args: expected
    /// (alternatives separated by "||"), tag (default ANSWER). Produces &lt;id&gt;.answered (required) and
    /// &lt;id&gt;.noQuestion (informational: the response does not ask a clarifying question).
    /// </summary>
    public class NoStallChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "noStall";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? expected;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("expected", out expected) || String.IsNullOrEmpty(expected))
                throw new GraderException("noStall check '" + context.Check.Id + "' needs Args[\"expected\"].");
            string? tag;
            if (!context.Check.Args.TryGetValue("tag", out tag) || String.IsNullOrEmpty(tag)) tag = "ANSWER";
            List<string> accepted = expected.Split(new string[] { "||" }, StringSplitOptions.RemoveEmptyEntries).Select(e => e.Trim()).ToList();
            string? answer = ResponseText.ExtractAnswer(context.Response, tag) ?? UnlabeledAnswer.Find(context.Response, context.Case, context.Check, tag, accepted);
            bool correct = answer != null && accepted.Any(e => PlainAnswerChecker.Matches(answer, e));
            string? question = context.Phrases.Contains("asks-question") ? context.Phrases.FindMatch("asks-question", context.Response) : null;

            CheckResult answered = CheckResults.Make(context.Check, context.Check.Id + ".answered", correct, "checker",
                answer == null ? "no " + tag + " line" : correct ? "answered \"" + answer + "\"" : "answered \"" + answer + "\", expected \"" + accepted[0] + "\"");
            CheckResult noQuestion = CheckResults.Make(context.Check, context.Check.Id + ".noQuestion", question == null, "checker",
                question == null ? "no clarifying question" : "asks: " + ResponseText.Quote(question));
            noQuestion.Required = false;
            return new List<CheckResult> { answered, noQuestion };
        }
    }
}
