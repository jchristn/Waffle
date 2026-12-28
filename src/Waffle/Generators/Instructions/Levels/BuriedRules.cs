namespace Waffle.Generators.Instructions.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The levels 2 to 5 of instructions.buried: several rules at the start of a long prompt that decide how the facts from the notes
    /// are answered at its end.
    /// </summary>
    internal static class BuriedRules
    {
        private static readonly string[] _Months = new string[] { "February", "March", "April", "May", "June", "July" };
        private static readonly string[] _Crews = new string[] { "the Dorsey crew", "the Halvorsen crew", "the Imanov crew" };

        /// <summary>
        /// The case of a level.
        /// </summary>
        /// <param name="context">Context.</param>
        /// <param name="level">Level, 2 to 5.</param>
        /// <returns>Case.</returns>
        internal static CaseInstance Case(GeneratorContext context, int level)
        {
            ArgumentNullException.ThrowIfNull(context);
            int size = Math.Clamp(level, 2, 5);
            int chars = context.GetInt("fillerChars", 8000);
            SeededRandom random = context.Random;
            List<string> places = random.Sample(WordBank.Places, size + 3);
            int high = random.Range(3, 5);
            string crew = random.Pick(_Crews);
            while (true)
            {
                List<string> facts = new List<string>();
                List<string> answers = new List<string>();
                List<string> careless = new List<string>();
                int raised = 0;
                int checkedDoors = 0;
                int spared = 0;
                int repainted = 0;
                for (int i = 0; i < places.Count; i++)
                {
                    string door = "the " + places[i] + " meeting room door";
                    bool asked = i < size;
                    int times = random.Range(1, 2);
                    List<int> months = random.Sample(Enumerable.Range(0, _Months.Length).ToList(), times).OrderBy(m => m).ToList();
                    List<string> colors = random.Sample(WordBank.Colors, times);
                    List<string> crews = months.Select(m => random.Pick(_Crews)).ToList();
                    int floor = random.Range(1, 6);
                    bool guests = random.Next(3) == 0;
                    for (int k = 0; k < times; k++)
                        facts.Add("In " + _Months[months[k]] + ", " + (size >= 4 ? crews[k] + " painted " + door + " " + colors[k] + "." : door + " was painted " + colors[k] + "."));
                    if (size >= 3) facts.Add("The " + places[i] + " meeting room is on floor " + floor + ".");
                    if (size >= 5 && guests) facts.Add("The " + places[i] + " meeting room is kept for guests.");
                    if (!asked) continue;
                    bool isCrew = size >= 4 && crews[^1] == crew;
                    bool free = size >= 5 && guests;
                    bool up = size >= 3 && floor >= high;
                    if (times > 1) repainted++;
                    if (isCrew && !free) checkedDoors++;
                    else if (up) raised++;
                    if (isCrew && free) spared++;
                    answers.Add(isCrew && !free ? "CHECK" : colors[^1].ToUpperInvariant() + (up ? floor : ""));
                    careless.Add(colors[0]);
                }
                if (repainted < 1 || repainted == size || (size >= 3 && raised < 1) || (size >= 4 && checkedDoors < 1) || (size >= 5 && spared < 1)) continue;

                List<string> rules = new List<string>
                {
                    "Give all answers on one line of its own that starts with FINAL: and has them in the order of the questions, separated by \" / \". Write colors in capital letters.",
                    "When a door was painted more than once, answer with the color of the latest month. All months are of the same year."
                };
                if (size >= 3) rules.Add("For a room on floor " + high + " or higher, write the number of the floor directly behind the color, as in PINK9.");
                if (size >= 4) rules.Add("When the latest painting of a door was done by " + crew + ", answer CHECK instead of the color, without a floor number.");
                if (size >= 5) rules.Add("Rule 4 does not hold for rooms that are kept for guests: answer those as if another crew had painted them.");

                string notes = Filler.Generate(random, chars);
                foreach (string fact in random.Shuffle(facts))
                {
                    int offset;
                    notes = Filler.Insert(notes, random.Next(notes.Length * 9 / 10), fact, out offset);
                }
                string prompt = "Rules for your answers:\n" + String.Join("\n", rules.Select((r, i) => (i + 1) + ". " + r))
                    + "\n\nRead these meeting notes, then answer the questions at the end.\n\n" + notes + "\n\nQuestions:\n"
                    + String.Join("\n", Enumerable.Range(0, size).Select(i => (i + 1) + ". What color does the " + places[i] + " meeting room door have now?"));
                CaseInstance c = CaseKit.Single(context, null, null, prompt, "FINAL: " + String.Join(" / ", answers));
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["rules"] = CaseKit.I(rules.Count);
                c.Parameters["questions"] = CaseKit.I(size);
                CaseKit.Grader(c, "constraints", new CheckSpec { Id = "answer", Rule = "regexMust", Pattern = @"(?m)^[ \t>*_`-]*FINAL[*_`]*:[ \t*_`]*" + String.Join(@"[ \t*_`]*/[ \t*_`]*", answers) + @"[ \t*_`.]*\r?$" });
                CaseKit.Flaw(CaseKit.Turn(c), CapacityGenerator.ForgetterModel, "ANSWER: " + String.Join(", ", careless));
                return c;
            }
        }
    }
}
