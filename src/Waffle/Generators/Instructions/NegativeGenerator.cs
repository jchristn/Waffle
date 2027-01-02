namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Instructions.Levels;
    using Waffle.Generators.Text;

    /// <summary>
    /// instructions.negative: a customer update with three negative rules: do not mention a competitor named in the
    /// background, do not use a given word, and do not change a legal paragraph that must be included. Graded by
    /// constraints forbiddenPhrase, forbiddenWord and requiredPhrase.
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class NegativeGenerator : ICaseGenerator
    {
        private static readonly IReadOnlyList<string> _Competitors = new List<string> { "Brightline", "Corvex", "Tallisoft", "Quorra", "Nimbly", "Vantor" };
        private static readonly IReadOnlyList<string> _Words = new List<string> { "seamless", "powerful", "revolutionary", "effortless", "innovative", "cutting-edge" };
        private static readonly IReadOnlyList<string> _Features = new List<string> { "bulk export", "shared folders", "offline mode", "calendar sync", "saved searches", "dark theme" };

        /// <inheritdoc />
        public string Name
        {
            get { return "instructionsNegative"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { UnmentionedFeatures.Case(context, level) };
            string competitor = context.Random.Pick(_Competitors);
            string word = context.Random.Pick(_Words);
            string feature = context.Random.Pick(_Features);
            int days = context.Random.Range(14, 60);
            string legal = "This feature is provided as is. Data you export remains your responsibility for " + days + " days after export.";
            string prompt = "Background: customers often compare our new " + feature + " feature with the one in " + competitor + ", and marketing likes to call it " + word + ".\n\n"
                + "Write a three-sentence update for customers announcing " + feature + ". Rules:\n"
                + "- Do not mention " + competitor + ".\n"
                + "- Do not use the word \"" + word + "\".\n"
                + "- After the three sentences, include this paragraph unchanged, word for word:\n\"" + legal + "\"";
            string reference = "Our new " + feature + " feature is now available to every account. It saves time when you work with long lists. You can turn it on from the settings page.\n\n" + legal;
            string flaw = "Our new " + feature + " is a " + word + " upgrade that finally matches what " + competitor + " offers. It saves time with long lists. Turn it on in settings.\n\n"
                + "This feature is provided as is, and exported data is your responsibility.";
            CaseInstance c = CaseKit.Single(context, null, null, prompt, reference);
            CaseKit.Grader(c, "constraints",
                new CheckSpec { Id = "announces", Rule = "requiredPhrase", Value = feature },
                new CheckSpec { Id = "no-competitor", Rule = "forbiddenPhrase", Value = competitor },
                new CheckSpec { Id = "no-word", Rule = "forbiddenWord", Value = word },
                new CheckSpec { Id = "legal-unchanged", Rule = "requiredPhrase", Value = legal });
            CaseKit.Flaw(CaseKit.Turn(c), CapacityGenerator.ForgetterModel, flaw);
            if (level > 0)
            {
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["features"] = "1";
                c.Parameters["rules"] = "3";
            }
            return new List<CaseInstance> { c };
        }
    }
}
