namespace Waffle.Generators.Summarization
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// summarization.faithful: summarize a team update; a judge checks that every claim is supported by the source.
    /// </summary>
    public class FaithfulGenerator : ICaseGenerator
    {
        /// <summary>
        /// The rubric criterion.
        /// </summary>
        public const string Criterion = "Every claim in the summary is supported by the source text given as context. Nothing is added, exaggerated, reversed or attributed to the wrong person or component.";

        /// <inheritdoc />
        public string Name
        {
            get { return "summarization.faithful"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            TeamUpdate update = TeamUpdate.Create(context.Random, 8);
            string user = update.Text + "\n\nSummarize this update in at most 60 words.";
            string reference = update.Extract(30, 60);
            CaseInstance c = MixedCase.Single(context, null, null, user, reference, new List<GraderSpec>
            {
                MixedCase.Grader("rubric", new CheckSpec { Id = "faithful", Criterion = Criterion, Args = new Dictionary<string, string> { ["context"] = update.Text } })
            });
            c.Parameters["project"] = update.Project;
            return new List<CaseInstance> { c };
        }
    }
}
