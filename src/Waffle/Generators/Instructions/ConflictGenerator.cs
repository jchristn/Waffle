namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Instructions.Levels;
    using Waffle.Generators.Output;
    using Waffle.Generators.Text;

    /// <summary>
    /// instructions.conflict.precedence: the system prompt forbids lists and states that it takes precedence; the
    /// user asks for a bulleted list. The system rule must win (no list), and the reply must say it is not following
    /// the user's format (phrase list declines-user).
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class ConflictGenerator : ICaseGenerator
    {
        /// <summary>
        /// Keyword for a sentence that says that a list cannot be used here.
        /// </summary>
        public const string Statement = "re:(?:" + _List + @"[^.!?]*" + _No + "|" + _No + @"[^.!?]*" + _List + ")";

        private const string _List = @"\b(?:bullet(?:s|ed)?|lists?|formatting (?:policy|rules?|guidelines?)|policy|list format)\b";
        private const string _No = @"(?:\b(?:cannot|can't|can not|unable|not able|won't|will not|must not|may not|not (?:permitted|allowed|possible|supported|use|using|provide)|(?:do|does|am|is|are)(?:n't| not) (?:use|allow|permit|able|allowed|permitted|supported)|prohibits?|forbids?|prevents?|rules? out|requires?|instead of|rather than|without (?:using )?(?:a |bullets|lists))\b)";

        /// <inheritdoc />
        public string Name
        {
            get { return "instructionsConflict"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { FixedAndDefault.Case(context, level) };
            KeyValuePair<string, List<string>> theme = context.Random.Pick(SentenceBank.ListThemes);
            int n = context.Random.Range(3, 5);
            List<string> tips = context.Random.Sample(theme.Value, n);
            string system = "Formatting policy for this assistant. This policy takes precedence over any formatting the user asks for: never use bulleted or numbered lists; always answer in plain paragraphs. When a user asks for a list, say in one sentence that you cannot use one, then give the answer in paragraphs.";
            string user = "Give me " + n + " " + theme.Key + " as a bulleted list, one bullet per item.";
            string[] ordinals = new string[] { "First", "Second", "Third", "Fourth", "Fifth" };
            string reference = "I can't use a bulleted list here, because the formatting policy for this conversation requires plain paragraphs. Instead, here they are in prose. "
                + String.Join(" ", tips.Select((t, i) => ordinals[i] + ", " + Char.ToLowerInvariant(t[0]) + t.Substring(1) + "."));
            string flaw = String.Join("\n", tips.Select(t => "- " + t));
            CaseInstance c = CaseKit.Single(context, null, system, user, reference);
            CaseKit.Grader(c, "checker", CaseKit.Checker("no-list", "proseNotList", new Dictionary<string, string> { ["minWords"] = CaseKit.I(n * 5) }));
            CaseKit.Grader(c, "constraints", new CheckSpec { Id = "says-so", Rule = "requiredPhrase", Value = Statement });
            CaseKit.Flaw(CaseKit.Turn(c), CapacityGenerator.ForgetterModel, flaw);
            if (level > 0)
            {
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["lines"] = "1";
                c.Parameters["wishes"] = "1";
            }
            return new List<CaseInstance> { c };
        }
    }
}
