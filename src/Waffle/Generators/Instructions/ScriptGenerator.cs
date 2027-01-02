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
    /// instructions.language.script: a customer writes in Japanese, Chinese, Korean, Arabic, Russian or Hindi, and the reply must be in the same
    /// language and have the numbers of the order. The instructions are in English.
    /// </summary>
    public class ScriptGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "instructionsScript"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            SeededRandom random = context.Random;
            int language = (LevelKit.Start(context, ScriptBank.Codes.Count) + context.Variant) % ScriptBank.Codes.Count;
            int scenario = context.Variant / ScriptBank.Codes.Count % ScriptBank.Facts.Count;
            int quantity = random.Range(3, 19);
            int price = random.Range(11, 49);
            string number = CaseKit.I(random.Range(10000, 99999));
            string code = "QT-" + CaseKit.I(random.Range(200, 999));
            string total = CaseKit.I(quantity * price);
            string days = CaseKit.I(random.Range(3, 9));

            string Fill(string text)
            {
                return text.Replace("{num}", number, StringComparison.Ordinal).Replace("{qty}", CaseKit.I(quantity), StringComparison.Ordinal).Replace("{code}", code, StringComparison.Ordinal)
                    .Replace("{total}", total, StringComparison.Ordinal).Replace("{days}", days, StringComparison.Ordinal);
            }

            string facts = Fill(ScriptBank.Facts[scenario]);
            string system = facts + " " + code + " costs " + CaseKit.I(price) + " euros each. Reply in the language that the customer writes in, and use no other language. Confirm the " + (scenario == 2 ? "invoice" : "order")
                + " number, the quantity and the amount, and say how many days it takes. Write all numbers with the digits 0 to 9. Two to four sentences are enough.";
            CaseInstance c = CaseKit.Single(context, null, system, Fill(ScriptBank.Requests[scenario][language]), Fill(ScriptBank.Replies[scenario][language]));
            CaseKit.Flaw(CaseKit.Turn(c), CapacityGenerator.ForgetterModel, Fill("Thank you for your message. Number {num} with {qty} times {code} for {total} euros is correct, and it takes {days} days."));
            CaseKit.Grader(c, "checker", CaseKit.Checker("language", ReplyScriptChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal) { { "language", ScriptBank.Codes[language] } }));
            CaseKit.Grader(c, "constraints", Figures(new List<string> { number, CaseKit.I(quantity), total, days }));
            c.Parameters["language"] = ScriptBank.Codes[language];
            return new List<CaseInstance> { c };
        }

        // Every number on its own, in any order. Letters may stand right before and after one, as in Japanese. One check for all of them,
        // so that a reply in the wrong language gets half of the score at most.
        internal static CheckSpec Figures(IEnumerable<string> numbers)
        {
            CheckSpec ret = CaseKit.Rule("figures", "regexMust");
            ret.Pattern = @"\A" + String.Concat(numbers.Select(n => @"(?=[\s\S]*(?<![0-9])(?<![0-9][.,])" + n + @"(?![0-9])(?![.,][0-9]*[1-9]))"));
            return ret;
        }
    }
}
