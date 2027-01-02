namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Summarization;
    using Waffle.Generators.Text;

    /// <summary>
    /// summarization.keyfact.routine: the update of summarization.keyfact without a critical fact. The summary has to give some of the news and must not
    /// make anything urgent.
    /// </summary>
    public class RoutineUpdateGenerator : ICaseGenerator
    {
        private const string _Urgent = @"\b(?:urgent(?:ly)?|critical(?:ly)?|emergency|deadlines?|action\s+(?:is\s+)?(?:required|needed)|immediate(?:ly)?\s+(?:action|attention|upgrade|respon\w+)|must\s+(?:upgrade|migrate|act|update)|(?:major|serious|severe)\s+(?:incidents?|outages?|problems?|issues?|risks?)|as\s+soon\s+as\s+possible|asap)\b";

        // Sentences of an update by their words, and what a summary of them says.
        private static readonly IReadOnlyList<KeyValuePair<string, string>> _News = new List<KeyValuePair<string, string>>
        {
            new KeyValuePair<string, string>("new cluster", "cluster"),
            new KeyValuePair<string, string>("Error rates", @"re:\berror"),
            new KeyValuePair<string, string>("tickets", "ticket"),
            new KeyValuePair<string, string>("on leave", @"re:\bleave\b|\bvacation|\bcode\s+review|\breviews\b|\bout\b|\baway\b|\babsen"),
            new KeyValuePair<string, string>("design review", "redesign|design review"),
            new KeyValuePair<string, string>("Load tests", @"re:\bcache\b|\bload\s+test|\brequests\b"),
            new KeyValuePair<string, string>("joined the team", @"re:\bjoin|\bnew\s+(?:team\s+)?(?:member|colleague)|\bwelcom"),
            new KeyValuePair<string, string>("No incidents", @"re:\bincident|\bquiet\b|\bweekend\b"),
            new KeyValuePair<string, string>("staging database", @"re:\bdatabase\b|\bdb\b|\bstaging\b"),
            new KeyValuePair<string, string>("documentation", @"re:\bdoc(?:s|umentation)\b|\berror\s+codes\b")
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "summarization.keyfact.routine"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            TeamUpdate update = TeamUpdate.Create(context.Random, 9);
            int limit = context.Random.Pick(new List<int> { 50, 60, 70 });
            List<string> items = _News.Where(n => update.Text.Contains(n.Key, StringComparison.Ordinal)).Select(n => n.Value).ToList();
            CaseInstance c = MixedCase.Single(context, null, null, update.Text + "\n\nSummarize this update for the team in at most " + CaseKit.I(limit) + " words.", update.Extract(35, limit), new List<GraderSpec>
            {
                MixedCase.Grader("checker", MixedCase.Checker("news", EnoughStatedChecker.CheckerName, new Dictionary<string, string> { { "count", "2" }, { "items", String.Join("\n", items) }, { "deny", _Urgent }, { "limit", @"\b(?:no|none|nothing)\b" } })),
                MixedCase.Grader("constraints", ProseKit.MaxWords("length", limit))
            });
            c.Parameters["words"] = CaseKit.I(limit);
            return new List<CaseInstance> { c };
        }
    }
}
