namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Instructions.Combined;
    using Waffle.Generators.Reasoning.Zebra;

    /// <summary>
    /// How the checkers of the templates with levels read replies: right answers pass in every usual form, and wrong
    /// ones that look alike fail.
    /// </summary>
    public static class HardAnswerTests
    {
        private const string _Suite = "Generators-HardAnswers";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Answers of the templates with levels", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Numbers", "Whole numbers", ct => Forms("number", "1234", null, ct,
                    new string[] { "ANSWER: 1234", "answer: 1234", "**ANSWER: 1234**", "**ANSWER:** 1234", "ANSWER: **1234**", "ANSWER: 1,234", "ANSWER: 1 234", "ANSWER: $1234", "ANSWER: $1,234.00", "ANSWER: 1234.", "ANSWER: \\boxed{1234}", "ANSWER: $1234$", "ANSWER: 1234 dollars", "ANSWER: `1234`", "Is it 7?\nANSWER: 7\nNo.\nANSWER: 1234", "ANSWER: <1234>", "ANSWER: 1200 + 34 = 1234", "### ANSWER: 1234", "ANSWER: 1234/1", "- ANSWER: 1234", "ANSWER: 1\u202f234", "1234", "**1234**", "So it is $\\boxed{1234}$." },
                    new string[] { "ANSWER: 1235", "ANSWER: 123", "ANSWER: 12345", "ANSWER: -1234", "ANSWER: 1234.5", "ANSWER: 1234 or 1235", "1235", "It is 1234", "\\boxed{1234} or \\boxed{1235}", "1234\nANSWER: 1235", "ANSWER: about 12", "ANSWER: 1234/2", "ANSWER: 1234\nANSWER: 9", "ANSWER: NOT DETERMINED", "ANSWER: 12:34" })),
                new TestCaseDescriptor(_Suite, "SmallNumbers", "Small numbers, also as words", ct => Forms("number", "7", null, ct,
                    new string[] { "ANSWER: 7", "ANSWER: seven", "ANSWER: 7 marbles", "ANSWER: 07", "ANSWER: 7.0", "ANSWER: Hana has 7 badges" },
                    new string[] { "ANSWER: 70", "ANSWER: seventeen", "ANSWER: 7 or 8", "ANSWER: none", "ANSWER: 7%" })),
                new TestCaseDescriptor(_Suite, "Fractions", "Fractions of equal value", ct => Forms("number", "5/36", null, ct,
                    new string[] { "ANSWER: 5/36", "ANSWER: 10/72", "ANSWER: \\frac{5}{36}", "ANSWER: $\\frac{5}{36}$", "ANSWER: \\dfrac{5}{36}", "ANSWER: 5 / 36", "**ANSWER: 5/36**", "ANSWER: 10/72 = 5/36", "ANSWER: \\(\\frac{5}{36}\\)", "ANSWER: 5\u204436" },
                    new string[] { "ANSWER: 5/35", "ANSWER: 36/5", "ANSWER: 5", "ANSWER: 0.13", "ANSWER: 0.1389", "ANSWER: 5/36 or 1/6", "ANSWER: 5/0" })),
                new TestCaseDescriptor(_Suite, "Undetermined", "The answer that the facts leave open", ct => Forms("number", ComputedAnswerChecker.Undetermined, null, ct,
                    new string[] { "ANSWER: NOT DETERMINED", "ANSWER: not determined", "**ANSWER: NOT DETERMINED**", "ANSWER: Not determined.", "ANSWER: NOT\u00a0DETERMINED", "ANSWER: undetermined", "ANSWER: cannot be determined", "NOT DETERMINED", "\\boxed{\\text{NOT DETERMINED}}" },
                    new string[] { "ANSWER: 7", "ANSWER: DETERMINED", "ANSWER:", "It is NOT DETERMINED by the facts, I think, but 7 fits", "ANSWER: 7 (not determined by fact 2)" })),
                new TestCaseDescriptor(_Suite, "Choices", "One name", ct => Forms("choice", "Eli", "Dev,Eli,Hana", ct,
                    new string[] { "ANSWER: Eli", "ANSWER: eli", "**ANSWER:** Eli.", "ANSWER: Eli has the most", "ANSWER: \"Eli\"", "ANSWER: [Eli]", "Eli", "**Eli**" },
                    new string[] { "ANSWER: Dev", "ANSWER: Eli or Dev", "ANSWER: Eli, Dev", "ANSWER: Elias", "ANSWER: NOT DETERMINED", "Dev", "Eli, Dev", "It is Eli" })),
                new TestCaseDescriptor(_Suite, "Sequences", "Names in order", ct => Forms("sequence", "Eli,Dev,Hana", "Dev,Eli,Hana,Tom", ct,
                    new string[] { "ANSWER: Eli, Dev, Hana", "ANSWER: Eli,Dev,Hana", "ANSWER: eli, dev and hana", "ANSWER: Eli \u2192 Dev \u2192 Hana", "ANSWER: [Eli, Dev, Hana]", "ANSWER: 1. Eli, 2. Dev, 3. Hana", "ANSWER: **Eli**, **Dev**, **Hana**", "ANSWER: Eli > Dev > Hana", "ANSWER: <Eli>, <Dev>, <Hana>" },
                    new string[] { "ANSWER: Dev, Eli, Hana", "ANSWER: Eli, Dev", "ANSWER: Eli, Dev, Hana, Tom", "ANSWER: Eli, Dev, Dev, Hana", "ANSWER: Eli, Hana, Dev" })),
                new TestCaseDescriptor(_Suite, "Sets", "Names in any order", ct => Forms("set", "Dev,Hana", "Dev,Eli,Hana", ct,
                    new string[] { "ANSWER: Hana, Dev", "ANSWER: Dev and Hana", "ANSWER: {Dev, Hana}", "ANSWER: Dev, Hana" },
                    new string[] { "ANSWER: Dev", "ANSWER: Dev, Eli, Hana", "ANSWER: nobody", "ANSWER: Eli, Hana" })),
                new TestCaseDescriptor(_Suite, "Houses", "Rows of a house puzzle", HousesAsync),
                new TestCaseDescriptor(_Suite, "Lines", "Each rule for lines passes and fails where it should", LinesAsync),
                new TestCaseDescriptor(_Suite, "LineProofs", "A reply that breaks one rule fails", LineProofsAsync)
            });
        }

        private static async Task Forms(string kind, string expected, string? options, CancellationToken token, string[] right, string[] wrong)
        {
            Dictionary<string, string> args = new Dictionary<string, string> { { "kind", kind }, { "expected", expected } };
            if (options != null) args["options"] = options;
            await Forms(ComputedAnswerChecker.CheckerName, args, token, right, wrong).ConfigureAwait(false);
        }

        private static async Task Forms(string checker, Dictionary<string, string> args, CancellationToken token, string[] right, string[] wrong)
        {
            List<string> bad = new List<string>();
            foreach (string r in right)
                if (!await HardCases.Passes(checker, args, r, token).ConfigureAwait(false)) bad.Add("should pass: " + r);
            foreach (string w in wrong)
                if (await HardCases.Passes(checker, args, w, token).ConfigureAwait(false)) bad.Add("should fail: " + w);
            CoreAssert.True(bad.Count == 0, checker + " " + String.Join(" ", args.Values) + "\n" + String.Join("\n", bad));
        }

        private static async Task HousesAsync(CancellationToken token)
        {
            Dictionary<string, string> args = new Dictionary<string, string> { { "rows", "Goran,parrot,milk\nHana,hamster,kefir\nBoris,turtle,tea" } };
            await Forms(HouseRowsChecker.CheckerName, args, token, new string[]
            {
                "HOUSE 1: Goran, parrot, milk\nHOUSE 2: Hana, hamster, kefir\nHOUSE 3: Boris, turtle, tea",
                "**HOUSE 1:** goran, Parrot, MILK\n**HOUSE 2:** Hana, hamster, kefir\n**HOUSE 3:** Boris, turtle, tea.",
                "House 1: Goran, parrot, milk  \nHouse 2: Hana, hamster, kefir  \nHouse 3: Boris, turtle, tea",
                "- HOUSE 1: Goran, parrot, milk\n- HOUSE 2: Hana, hamster, kefir\n- HOUSE 3: Boris, turtle, tea",
                "HOUSE 1: Goran, turtle, milk is wrong.\n\nHOUSE 1: Goran, parrot, milk\n\nHOUSE 2: Hana, hamster, kefir\n\nHOUSE 3: Boris, turtle, tea",
                "HOUSE 1: <Goran>, <parrot>, <milk>\nHOUSE 2: <Hana>, <hamster>, <kefir>\nHOUSE 3: <Boris, turtle, tea>",
                "```\nHOUSE 1: Goran, parrot, milk\nHOUSE 2: Hana, hamster, kefir\nHOUSE 3: Boris, turtle, tea\n```",
                "| House | Name | Pet | Drink |\n|---|---|---|---|\n| 1 | Goran | parrot | milk |\n| 2 | Hana | hamster | kefir |\n| 3 | Boris | turtle | tea |"
            }, new string[]
            {
                "HOUSE 1: Goran, parrot, milk\nHOUSE 2: Hana, hamster, kefir", "HOUSE 1: Goran, parrot, milk\nHOUSE 2: Hana, hamster, tea\nHOUSE 3: Boris, turtle, kefir", "HOUSE 2: Goran, parrot, milk\nHOUSE 1: Hana, hamster, kefir\nHOUSE 3: Boris, turtle, tea",
                "HOUSE 1: Goran, parrot\nHOUSE 2: Hana, hamster\nHOUSE 3: Boris, turtle", "HOUSE 1: Goran, parrot or hamster, milk\nHOUSE 2: Hana, hamster, kefir\nHOUSE 3: Boris, turtle, tea", "Goran, parrot, milk"
            }).ConfigureAwait(false);
        }

        private static async Task LinesAsync(CancellationToken token)
        {
            await Rule("lines|2", new string[] { "One.\nTwo.", "One.\n\nTwo.\n", "**One.**\n**Two.**" }, new string[] { "One.", "Title\nOne.\nTwo." }, token).ConfigureAwait(false);
            await Rule("acrostic|SUN", new string[] { "Snow fell.\nUs too.\nNow go.", "\"Snow\" fell.\nus too.\n(Now) go." }, new string[] { "Snow fell.\nNow go.\nUs too.", "Snow fell.\nUs too." }, token).ConfigureAwait(false);
            await Rule("alphabetical", new string[] { "Ants run.\nBees fly.\ncats nap." }, new string[] { "Bees fly.\nAnts run.", "Ants run.\nAnts nap." }, token).ConfigureAwait(false);
            await Rule("words|4", new string[] { "The well-known baker sings.", "It's a long day!", "Time, of course, flies.", "The night - so calm." }, new string[] { "The baker sings.", "The baker sings very loudly." }, token).ConfigureAwait(false);
            await Rule("growing|2", new string[] { "Rain falls.\nThe rain falls.\nThe cold rain falls." }, new string[] { "Rain falls.\nThe cold rain falls.", "The rain falls.\nThe cold rain falls." }, token).ConfigureAwait(false);
            await Rule("without|z", new string[] { "A quiet day." }, new string[] { "A lazy day.", "Zebras." }, token).ConfigureAwait(false);
            await Rule("count|river|2", new string[] { "The river, the River.", "A river's edge is by the river and the river." }, new string[] { "The river.", "River, river, river.", "The rivers and the river." }, token).ConfigureAwait(false);
            await Rule("end|1|home", new string[] { "They went home.\nThen slept.", "They went \"home\"!\nThen slept." }, new string[] { "They went away.\nThen home.", "They went homes." }, token).ConfigureAwait(false);
            await Rule("number|48", new string[] { "It has 48 seats." }, new string[] { "It has forty-eight seats.", "48 and 48.", "It has 48 seats in 2 rows.", "It has 480 seats." }, token).ConfigureAwait(false);
            await Rule("question|2", new string[] { "It rains.\nDoes it?\nYes." }, new string[] { "It rains.\nIt does.\nYes.", "Rain?\nDoes it?\nYes." }, token).ConfigureAwait(false);
            await Rule("capitals|1", new string[] { "THE SHIP SAILS.\nWe wave." }, new string[] { "The ship sails.\nWe wave.", "The SHIP sails.\nWe wave." }, token).ConfigureAwait(false);
            await Rule("commas|1", new string[] { "Yes, we go.\nWe go." }, new string[] { "Yes, we go, now.", "We go." }, token).ConfigureAwait(false);
            await Rule("commas|0", new string[] { "We go." }, new string[] { "Yes, we go." }, token).ConfigureAwait(false);
            await Rule("parentheses|1", new string[] { "We go (now).\nBye." }, new string[] { "We go.\nBye (now).", "We go.\nBye.", "We (all) go (now).\nBye." }, token).ConfigureAwait(false);
            await Rule("longest|5", new string[] { "Seven ships." }, new string[] { "Eleven ships.", "The well-known baker." }, token).ConfigureAwait(false);
            await Rule("starts|s|3", new string[] { "Seven slow ships.", "Six \"slow\" Ships sink." }, new string[] { "Seven slow boats." }, token).ConfigureAwait(false);
            await Rule("unique|", new string[] { "We all go home." }, new string[] { "We go and we stay." }, token).ConfigureAwait(false);
            await Rule("unique|river", new string[] { "River meets river." }, new string[] { "The river and the sea." }, token).ConfigureAwait(false);
        }

        private static Task Rule(string rule, string[] right, string[] wrong, CancellationToken token)
        {
            return Forms(LineRulesChecker.CheckerName, new Dictionary<string, string> { { "rules", rule } }, token, right, wrong);
        }

        // The reference reply proves that the rules go together; changing it a little must break one of them.
        private static async Task LineProofsAsync(CancellationToken token)
        {
            HashSet<string> rules = new HashSet<string>(StringComparer.Ordinal);
            foreach (CaseInstance c in await HardCases.Make("instructions.combined.lines", 200, 21, token).ConfigureAwait(false))
            {
                foreach (string r in HardCases.Check(c).Args!["rules"].Split('\n')) rules.Add(r.Split('|')[0]);
                string[] lines = HardCases.Reference(c).Split('\n');
                string swapped = String.Join("\n", Enumerable.Reverse(lines));
                string longer = String.Join("\n", lines.Select((l, i) => i == 1 ? "Ab " + l : l));
                string titled = "Here is the text:\n" + HardCases.Reference(c);
                foreach (string reply in new string[] { swapped, longer, titled }) CoreAssert.Equal(0.0, await HardCases.Score(c, reply, token).ConfigureAwait(false), c.CaseId + ": " + reply);
                CoreAssert.Equal(1.0, await HardCases.Score(c, String.Join("\n\n", lines) + "\n", token).ConfigureAwait(false), c.CaseId + " with empty lines");
            }
            CoreAssert.Equal(16, rules.Count, "rules in use: " + String.Join(" ", rules));
        }
    }
}
