namespace Waffle.Generators.Summarization
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// summarization.length: summarize a team update within a word range, naming the project.
    /// </summary>
    public class LengthGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "summarization.length"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            TeamUpdate update = TeamUpdate.Create(context.Random, 10);
            int min = context.Random.Pick(new List<int> { 25, 30, 35, 40 });
            int max = min + 20;
            string user = update.Text + "\n\nSummarize this update in " + MixedCase.Int(min) + " to " + MixedCase.Int(max) + " words. Name the project.";
            string reference = update.Extract(min, max);
            CheckSpec range = MixedCase.Rule("length", "wordsRange");
            range.Min = min;
            range.Max = max;
            CheckSpec project = MixedCase.Rule("project", "requiredPhrase");
            project.Value = update.Project;
            CaseInstance c = MixedCase.Single(context, null, null, user, reference, new List<GraderSpec>
            {
                MixedCase.Grader("constraints", range, project)
            });
            MixedCase.Flaw(c, Prose.ProseKit.SloppySummarizer, "The team had a good week. " + Prose.ProseKit.Fluff(max + 20));
            c.Parameters["min"] = MixedCase.Int(min);
            c.Parameters["max"] = MixedCase.Int(max);
            return new List<CaseInstance> { c };
        }
    }
}
