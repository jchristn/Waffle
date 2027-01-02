namespace Waffle.Generators.Output
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Output.Layout;
    using Waffle.Generators.Text;

    /// <summary>
    /// output.drift.long: a 40-item list where every line must follow the same format ("12. WORD (5)"). One required
    /// check per item (group "item"), so the trial score shows how far into the list the format held.
    /// </summary>
    public class DriftGenerator : ICaseGenerator
    {
        internal static readonly IReadOnlyList<string> Words = new List<string>
        {
            "apple", "anchor", "basket", "beacon", "candle", "canyon", "dragon", "ember", "falcon", "garden", "harbor", "island",
            "jacket", "kettle", "ladder", "meadow", "needle", "orange", "pepper", "quartz", "rabbit", "saddle", "tunnel", "umbrella",
            "velvet", "walnut", "yogurt", "zipper", "bridge", "castle", "desert", "forest", "glacier", "hammer", "jungle", "lantern",
            "marble", "nickel", "oyster", "pillow", "river", "silver", "timber", "violin", "window", "button", "cactus", "pencil",
            "rocket", "sponge", "tomato", "wallet", "copper", "dolphin", "feather", "helmet", "magnet", "parrot", "shovel", "turtle"
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "outputDrift"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { DriftCases.Make(context, level) };
            int count = context.GetInt("items", 40);
            List<string> words = context.Random.Sample(Words, count);
            StringBuilder reference = new StringBuilder();
            StringBuilder flaw = new StringBuilder();
            List<CheckSpec> checks = new List<CheckSpec>();
            for (int i = 0; i < count; i++)
            {
                string line = (i + 1) + ". " + words[i].ToUpperInvariant() + " (" + words[i].Length + ")";
                reference.Append(line).Append('\n');
                flaw.Append(i < count / 2 ? line : (i + 1) + ". " + Char.ToUpperInvariant(words[i][0]) + words[i].Substring(1) + " " + OutputFlaws.EmDash + " " + words[i].Length + " letters").Append('\n');
                checks.Add(new CheckSpec
                {
                    Id = "item-" + (i + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture),
                    Rule = "regexMust",
                    Pattern = "(?m)^" + (i + 1) + @"\. " + Regex.Escape(words[i].ToUpperInvariant()) + @" \(" + words[i].Length + @"\)\.?[ \t]*$",
                    Group = "item"
                });
            }
            string prompt = "For each of the " + count + " words below, write one line in the form <number>. <WORD IN CAPITAL LETTERS> (<number of letters>), "
                + "for example: 1. APPLE (5). Keep the given order, number the lines from 1, and output only the " + count + " lines.\n\nWords: " + String.Join(", ", words);
            CaseInstance c = CaseKit.Single(context, null, null, prompt, reference.ToString().TrimEnd());
            c.Parameters["items"] = CaseKit.I(count);
            c.Graders.Add(new GraderSpec { Type = "constraints", Checks = checks });
            CaseKit.Flaw(CaseKit.Turn(c), OutputFlaws.Model, flaw.ToString().TrimEnd());
            if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            return new List<CaseInstance> { c };
        }
    }
}
