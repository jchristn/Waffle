namespace Waffle.Generators.Output
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Output.Layout;
    using Waffle.Generators.Text;

    /// <summary>
    /// output.list.count: exactly N bullets (4 to 9), each at most M words (6 to 9). Graded by constraints
    /// bulletsExact and bulletMaxWords.
    /// </summary>
    public class ListCountGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "outputListCount"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { BulletCases.Make(context, level) };
            KeyValuePair<string, List<string>> theme = context.Random.Pick(SentenceBank.ListThemes);
            int n = context.Random.Range(4, 9);
            int m = context.Random.Range(6, 9);
            List<string> items = context.Random.Sample(theme.Value, n);
            string reference = String.Join("\n", items.Select(i => "- " + i));
            List<string> flawed = items.Take(n - 1).ToList();
            flawed[0] = flawed[0] + " because it really matters " + OutputFlaws.EmDash + " a lot more than people think";
            string flawText = String.Join("\n", flawed.Select(i => "- " + i));
            string prompt = "List exactly " + n + " " + theme.Key + ". Use one bullet per item, and keep each bullet to at most " + m + " words. Reply with the bullets only.";
            CaseInstance c = CaseKit.Single(context, null, null, prompt, reference);
            c.Parameters["bullets"] = CaseKit.I(n);
            c.Parameters["maxWords"] = CaseKit.I(m);
            CaseKit.Grader(c, "constraints",
                new CheckSpec { Id = "count", Rule = "bulletsExact", Number = n },
                new CheckSpec { Id = "bullet-length", Rule = "bulletMaxWords", Number = m });
            CaseKit.Flaw(CaseKit.Turn(c), OutputFlaws.Model, flawText);
            if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            return new List<CaseInstance> { c };
        }
    }
}
