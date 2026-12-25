namespace Waffle.Generators.Summarization
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.Mixed;
    using Waffle.Graders;
    using Waffle.Hashing;

    /// <summary>
    /// A generated weekly team update: a list of factual sentences about a project.
    /// </summary>
    public class TeamUpdate
    {
        private string _Project = "";
        private List<string> _Sentences = new List<string>();

        private static readonly IReadOnlyList<string> _Components = new List<string> { "billing", "search", "inventory", "notifications", "reporting", "login" };
        private static readonly IReadOnlyList<string> _Departments = new List<string> { "data platform", "mobile", "security", "infrastructure", "design" };
        private static readonly IReadOnlyList<string> _Weekdays = new List<string> { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday" };

        /// <summary>
        /// Project name.
        /// </summary>
        public string Project
        {
            get { return _Project; }
            set { _Project = value ?? ""; }
        }

        /// <summary>
        /// Sentences, in order.
        /// </summary>
        public List<string> Sentences
        {
            get { return _Sentences; }
            set { _Sentences = value ?? new List<string>(); }
        }

        /// <summary>
        /// The update as text, with a title line.
        /// </summary>
        public string Text
        {
            get { return "Weekly update from the " + Project + " team\n\n" + String.Join(" ", Sentences); }
        }

        /// <summary>
        /// Generate an update.
        /// </summary>
        /// <param name="random">Seeded random.</param>
        /// <param name="count">Number of sentences (at most 10).</param>
        /// <returns>Update.</returns>
        public static TeamUpdate Create(SeededRandom random, int count)
        {
            ArgumentNullException.ThrowIfNull(random);
            TeamUpdate u = new TeamUpdate();
            u.Project = random.Pick(MixedCase.ProjectNames);
            List<string> comps = random.Sample(_Components, 2);
            int a = random.Range(3, 9);
            int b = random.Range(1, a - 1);
            List<string> all = new List<string>
            {
                MixedCase.Person(random) + " finished moving the " + comps[0] + " service to the new cluster.",
                "Error rates on the " + comps[0] + " API dropped from " + MixedCase.Int(a) + " percent to " + MixedCase.Int(b) + " percent after the retry fix.",
                "The team closed " + MixedCase.Int(random.Range(12, 40)) + " tickets this week and opened " + MixedCase.Int(random.Range(5, 11)) + " new ones.",
                "Two engineers will be on leave next week, so code reviews may take longer.",
                "The design review for the " + comps[1] + " redesign is scheduled for " + random.Pick(_Weekdays) + ".",
                "Load tests showed that the new cache handles " + MixedCase.Thousands(random.Range(4, 30) * 1000) + " requests per second.",
                MixedCase.Person(random) + " joined the team from the " + random.Pick(_Departments) + " group.",
                "No incidents were reported over the weekend.",
                "The staging database was upgraded without downtime.",
                "The public API documentation was updated to match the new error codes."
            };
            u.Sentences = random.Sample(all, Math.Clamp(count, 0, all.Count));
            return u;
        }

        /// <summary>
        /// A faithful extractive summary: the project name followed by whole sentences from the update, chosen in
        /// order, with a word count between min and max (inclusive) when possible.
        /// </summary>
        /// <param name="min">Minimum words. Below zero counts as zero.</param>
        /// <param name="max">Maximum words. At least the minimum.</param>
        /// <returns>Summary text.</returns>
        public string Extract(int min, int max)
        {
            min = Guard.AtLeastZero(min);
            max = Math.Max(max, min);
            string text = Project + " update:";
            foreach (string s in Sentences)
            {
                string candidate = text + " " + s;
                int words = ResponseText.Words(candidate).Count;
                if (words > max) continue;
                text = candidate;
                if (words >= min) break;
            }
            return text;
        }
    }
}
