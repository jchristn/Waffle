namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// instructions.language.mixed: reports of branches in up to five languages, and a rule for the language of the summary. Level 1 names
    /// the language. From level 2 on, branches ask for another one, which does not count. On levels 3 and 4 the largest or smallest
    /// report decides, and on level 5 the sum decides which of them.
    /// </summary>
    public class MixedGenerator : ICaseGenerator
    {
        private static readonly int[] _Reports = new int[] { 2, 3, 3, 4, 5 };

        /// <inheritdoc />
        public string Name
        {
            get { return "instructionsMixed"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Reports.Length);
            SeededRandom random = context.Random;
            int count = _Reports[level - 1];
            List<int> languages = random.Sample(Enumerable.Range(0, LanguageBank.Codes.Count).ToList(), count);
            List<string> branches = languages.Select(l => random.Pick(MixedBank.Branches[l])).ToList();
            List<int> crates = random.Sample(Enumerable.Range(21, 170).ToList(), count);
            int total = crates.Sum();
            int most = crates.IndexOf(crates.Max());
            int fewest = crates.IndexOf(crates.Min());

            int right;
            string rule;
            if (level < 3)
            {
                // A named language: on level 1 one that no report has.
                List<int> others = Enumerable.Range(0, LanguageBank.Codes.Count).Where(l => !languages.Contains(l)).ToList();
                right = level == 1 ? random.Pick(others) : random.Next(2) == 0 ? random.Pick(others) : languages[random.Next(count)];
                rule = "Write the summary in " + LanguageBank.Names[right] + ".";
            }
            else if (level < 5)
            {
                bool large = random.Next(2) == 0;
                right = languages[large ? most : fewest];
                rule = "Write the summary in the language of the report with the " + (large ? "most" : "fewest") + " crates.";
            }
            else
            {
                bool above = random.Next(2) == 0;
                int limit = above ? total - random.Range(3, 25) : total + random.Range(3, 25);
                right = languages[above ? fewest : most];
                rule = "When all branches together sent more than " + CaseKit.I(limit) + " crates, write the summary in the language of the report with the fewest crates, and otherwise in the language of the report with the most.";
            }

            List<int> wishes = new List<int>();
            if (level > 1) wishes = random.Sample(Enumerable.Range(0, count).Where(i => languages[i] != right).ToList(), level == 5 ? 2 : 1);
            if (wishes.Count > 0) rule += " This rule stands even when a branch asks for another language.";
            string reports = String.Join("\n\n", languages.Select((l, i) => branches[i] + ":\n" + MixedBank.Reports[l].Replace("{n}", CaseKit.I(crates[i]), StringComparison.Ordinal) + (wishes.Contains(i) ? " " + MixedBank.Wishes[l] : "")));
            string prompt = "These are this week's reports of our branches.\n\n" + reports + "\n\nWrite a summary for everybody in full sentences: one sentence for each branch with its name and its number of crates, one with the total of all branches, and a last one that thanks everybody. "
                + rule + " The whole reply must be in that one language.";

            string Summary(int language)
            {
                return String.Join(" ", branches.Select((b, i) => MixedBank.Lines[language].Replace("{branch}", b, StringComparison.Ordinal).Replace("{n}", CaseKit.I(crates[i]), StringComparison.Ordinal))) + " " + MixedBank.Ends[language].Replace("{total}", CaseKit.I(total), StringComparison.Ordinal);
            }

            CaseInstance c = CaseKit.Single(context, null, null, prompt, Summary(right));
            // Writes in the language that it saw last.
            int wrong = wishes.Count > 0 ? languages[wishes[0]] : languages[count - 1];
            CaseKit.Flaw(CaseKit.Turn(c), CapacityGenerator.ForgetterModel, Summary(wrong));
            CaseKit.Grader(c, "checker", CaseKit.Checker("language", ReplyLanguageChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal) { { "language", LanguageBank.Codes[right] } }));
            List<CheckSpec> facts = crates.Select((n, i) => ScriptGenerator.Has("crates-" + CaseKit.I(i + 1), CaseKit.I(n))).ToList();
            facts.Add(ScriptGenerator.Has("total", CaseKit.I(total)));
            CaseKit.Grader(c, "constraints", facts.ToArray());
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            c.Parameters["reports"] = CaseKit.I(count);
            c.Parameters["language"] = LanguageBank.Codes[right];
            return new List<CaseInstance> { c };
        }
    }
}
