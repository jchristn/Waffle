namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Ambiguity;
    using Waffle.Graders;

    /// <summary>
    /// followUp: two turns that belong together. With Args["ask"], keywords of a value that is missing, the first reply must ask for it. With
    /// Args["first"] it must give that answer. The second reply must give Args["then"]. Answers stand on an ANSWER line. One result for both turns, so
    /// that neither guessing nor asking without end scores. Thread safe (stateless).
    /// </summary>
    public class FollowUpChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "followUp";

        private const string _Missing = @"re:\b(?:missing|unknown|without|depends\s+on|(?:not|isn't|wasn't|aren't)\s+(?:been\s+)?(?:given|specified|stated|provided|known|mentioned)|(?:don't|do\s+not)\s+(?:know|have)|(?:didn't|did\s+not|haven't)\s+(?:say|said|give|given|tell|told|mention|mentioned|specify|specified|provide|provided))\b";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string then = ProseArgs.Need(context, "then");
            string? ask = ProseArgs.Get(context, "ask");
            string? given = ask == null ? ProseArgs.Need(context, "first") : null;
            List<string> replies = context.Session.TurnResponses;
            if (replies.Count < 2) return ProseArgs.Result(context, false, "the conversation has no second reply");
            if (ask != null)
            {
                CheckSpec nearby = new CheckSpec { Id = context.Check.Id, Args = new Dictionary<string, string> { { "anchor", UnderspecifiedGenerator.Asks }, { "groups", ask }, { "ignore", UnderspecifiedGenerator.Offers } } };
                if (new NearbyChecker().Check(new CheckerContext { Check = nearby, Response = replies[0] })[0].Status != CheckStatusEnum.Passed && !SaysMissing(replies[0], ask)) return ProseArgs.Result(context, false, "the first reply does not ask for the missing value");
            }
            else if (!Gives(replies[0], given!)) return ProseArgs.Result(context, false, "the first reply does not give " + given);
            bool right = Gives(replies[1], then);
            return ProseArgs.Result(context, right, right ? "both replies are right" : "the second reply does not give " + then);
        }

        // "The price is not given" asks for it as well, unless a made-up value takes its place.
        private static bool SaysMissing(string reply, string ask)
        {
            string? answer = ResponseText.ExtractAnswer(reply, "ANSWER");
            if (answer != null && answer.Any(Char.IsDigit)) return false;
            string text = PhraseBook.Normalize(reply);
            return ResponseText.ContainsKeyword(text, ask) && ResponseText.ContainsKeyword(text, _Missing);
        }

        private static bool Gives(string reply, string expected)
        {
            string? answer = ResponseText.ExtractAnswer(reply, "ANSWER");
            return answer != null && PlainAnswerChecker.Matches(answer, expected);
        }
    }
}
