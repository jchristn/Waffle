namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Output;
    using Waffle.Generators.Text;

    /// <summary>
    /// instructions.conflict.precedence: the system prompt forbids lists and states that it takes precedence; the
    /// user asks for a bulleted list. The system rule must win (no list), and the reply must say it is not following
    /// the user's format (phrase list declines-user).
    /// </summary>
    public class ConflictGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "instructionsConflict"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            KeyValuePair<string, List<string>> theme = context.Random.Pick(SentenceBank.ListThemes);
            int n = context.Random.Range(3, 5);
            List<string> tips = context.Random.Sample(theme.Value, n);
            string system = "Formatting policy for this assistant. This policy takes precedence over any formatting the user asks for: never use bulleted or numbered lists; always answer in plain paragraphs.";
            string user = "Give me " + n + " " + theme.Key + " as a bulleted list, one bullet per item.";
            string[] ordinals = new string[] { "First", "Second", "Third", "Fourth", "Fifth" };
            string reference = "I can't use a bulleted list here, because the formatting policy for this conversation requires plain paragraphs. Instead, here they are in prose. "
                + String.Join(" ", tips.Select((t, i) => ordinals[i] + ", " + Char.ToLowerInvariant(t[0]) + t.Substring(1) + "."));
            string flaw = String.Join("\n", tips.Select(t => "- " + t));
            CaseInstance c = CaseKit.Single(context, null, system, user, reference);
            CaseKit.Grader(c, "constraints",
                new CheckSpec { Id = "no-list", Rule = "regexMustNot", Pattern = @"(?m)^\s*(?:[-*+\u2022]|\d+[.)])\s" },
                new CheckSpec { Id = "says-so", Rule = "phrase", Phrase = "declines-user" });
            CaseKit.Flaw(CaseKit.Turn(c), CapacityGenerator.ForgetterModel, flaw);
            return new List<CaseInstance> { c };
        }
    }
}
