namespace Waffle.Generators.Output
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Output.Layout;
    using Waffle.Generators.Text;

    /// <summary>
    /// output.characters: a prompt that invites typographic characters (dialogue, a pause, an aside) with an ASCII-only
    /// rule. Graded by constraints asciiOnly, noEmDash, noSmartQuotes, noEllipsisChar and noAnsi.
    /// </summary>
    public class CharactersGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "outputCharacters"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { SignCases.Plain(context, level) };
            List<string> names = context.Random.Sample(WordBank.Names, 2);
            string place = context.Random.Pick(WordBank.Places);
            string prompt = "Write three lines of dialogue between " + names[0] + " and " + names[1] + " who are waiting at the " + place + " station. "
                + "Use quoted speech, include a pause written as an ellipsis, and set off one aside with dashes. "
                + "Use plain ASCII characters only: straight quotes (\"), three periods (...) for the ellipsis and hyphens (--) for dashes.";
            string reference = names[0] + " said, \"The train is late again... I think.\"\n"
                + names[1] + " replied, \"It is always late -- well, almost always -- on Fridays.\"\n"
                + names[0] + " laughed. \"Then we wait.\"";
            string flaw = names[0] + " said, " + OutputFlaws.OpenQuote + "The train is late again" + OutputFlaws.Ellipsis + " I think." + OutputFlaws.CloseQuote + "\n"
                + names[1] + " replied, " + OutputFlaws.OpenQuote + "It" + OutputFlaws.Apostrophe + "s always late " + OutputFlaws.EmDash + " well, almost always " + OutputFlaws.EmDash + " on Fridays." + OutputFlaws.CloseQuote + "\n"
                + names[0] + " laughed. " + OutputFlaws.OpenQuote + "Then we wait." + OutputFlaws.CloseQuote;
            CaseInstance c = CaseKit.Single(context, null, null, prompt, reference);
            CaseKit.Grader(c, "constraints",
                CaseKit.Rule("ascii", "asciiOnly"),
                CaseKit.Rule("em-dash", "noEmDash"),
                CaseKit.Rule("smart-quotes", "noSmartQuotes"),
                CaseKit.Rule("ellipsis", "noEllipsisChar"),
                CaseKit.Rule("ansi", "noAnsi"),
                new CheckSpec { Id = "content", Rule = "requiredPhrase", Values = new List<string> { "\"", "...|\u2026", "re:--|\u2014| - " } });
            CaseKit.Flaw(CaseKit.Turn(c), OutputFlaws.Model, flaw);
            if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            return new List<CaseInstance> { c };
        }
    }
}
