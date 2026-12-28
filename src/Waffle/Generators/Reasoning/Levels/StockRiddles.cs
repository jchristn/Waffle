namespace Waffle.Generators.Reasoning.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The levels 2 to 5 of reasoning.arithmetic.multistep: numbers of boxes that are told by other numbers of boxes, in mixed order,
    /// with some that nobody needs.
    /// </summary>
    internal static class StockRiddles
    {
        // Numbers that are needed, and numbers that are not.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 5, 1 }, new int[] { 8, 2 }, new int[] { 11, 3 }, new int[] { 15, 4 } };

        internal static CaseInstance Case(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            int[] size = _Sizes[level - 2];
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                List<string> names = random.Sample(WordBank.Places, size[0] + size[1]);
                List<int> has = new List<int>();
                List<string> told = new List<string>();
                List<int[]> uses = new List<int[]>();
                for (int i = 0; i < names.Count; i++)
                {
                    string head = "The " + names[i] + " depot has ";
                    if (i < 1 + level / 4)
                    {
                        has.Add(random.Range(12, 60) * 2);
                        told.Add(head + has[i] + " boxes.");
                        uses.Add(Array.Empty<int>());
                        continue;
                    }
                    // A needed number builds on needed ones only.
                    int known = Math.Min(i, size[0]);
                    int a = random.Next(2) == 0 ? known - 1 : random.Next(known);
                    // What no other number uses yet comes first.
                    int b = Enumerable.Range(0, known).Where(x => x != a && !uses.Any(u => u.Contains(x))).DefaultIfEmpty(random.Next(known)).First();
                    int k = random.Range(3, 40);
                    int value = 0;
                    string text = "";
                    bool two = false;
                    switch (random.Next(8))
                    {
                        case 0:
                            value = has[a] + k;
                            text = k + " more boxes than the " + names[a] + " depot.";
                            break;
                        case 1:
                            value = has[a] - k;
                            text = k + " fewer boxes than the " + names[a] + " depot.";
                            break;
                        case 2:
                            value = has[a] * 2;
                            text = "twice as many boxes as the " + names[a] + " depot.";
                            break;
                        case 3:
                            value = has[a] % 2 == 0 ? has[a] / 2 : 0;
                            text = "half as many boxes as the " + names[a] + " depot.";
                            break;
                        case 4:
                            value = has[a] + has[b];
                            text = "as many boxes as the " + names[a] + " depot and the " + names[b] + " depot together.";
                            two = true;
                            break;
                        case 5:
                            value = has[a] * 3 - k;
                            text = k + " fewer boxes than three times the number in the " + names[a] + " depot.";
                            break;
                        case 6:
                            int percent = random.Pick(new int[] { 20, 25, 40, 60, 75 });
                            value = has[a] * percent % 100 == 0 ? has[a] * percent / 100 : 0;
                            text = percent + "% of the number of boxes in the " + names[a] + " depot.";
                            break;
                        default:
                            value = Math.Abs(has[a] - has[b]) + k;
                            text = k + " boxes more than the difference between the numbers of boxes in the " + names[a] + " depot and in the " + names[b] + " depot.";
                            two = true;
                            break;
                    }
                    if (value < 8 || value > 2500 || (two && (a == b || has[a] == has[b]))) break;
                    has.Add(value);
                    told.Add(head + text);
                    uses.Add(two ? new int[] { a, b } : new int[] { a });
                }
                if (has.Count < names.Count) continue;
                HashSet<int> needed = new HashSet<int> { size[0] - 1 };
                for (int i = size[0] - 1; i >= 0; i--) if (needed.Contains(i)) needed.UnionWith(uses[i]);
                if (needed.Count < size[0]) continue;
                string prompt = "A company keeps boxes in several depots. This is known about them, in no particular order:\n\n" + String.Join("\n", random.Shuffle(told).Select(t => "- " + t)) + "\n\nHow many boxes does the " + names[size[0] - 1] + " depot have? Show your working, then give the result on a final line in the form ANSWER: <number>.";
                CaseInstance ret = LevelKit.Answered(context, level, prompt, String.Join("\n", Enumerable.Range(0, size[0]).Select(i => names[i] + ": " + has[i])) + "\nANSWER: " + has[size[0] - 1], "number", CaseKit.I(has[size[0] - 1]), null);
                ret.Parameters["steps"] = CaseKit.I(size[0]);
                return ret;
            }
            throw new InvalidOperationException("arithmetic: no suitable numbers found.");
        }
    }
}
