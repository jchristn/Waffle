namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;

    /// <summary>
    /// The templates for following links, space, first mistakes and damaged tables: one right answer that a second program finds
    /// from the prompt, no cheap guess that works, and answers in other forms.
    /// </summary>
    public static class SkillTests
    {
        private const string _Suite = "Generators-Skills";
        private const string _Links = "context.links.follow";
        private const string _Space = "reasoning.space.layout";
        private const string _Mistake = "reasoning.mistake.first";
        private const string _Repair = "reasoning.table.repair";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Following links, space, first mistakes and damaged tables", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Links", "Reading the notes gives every place", ct => Compare(_Links, 60, 10, LinksReader.Solve, ct)),
                new TestCaseDescriptor(_Suite, "Space", "Moving, unfolding and placing gives every key, and one arrangement fits each board", ct => Compare(_Space, 150, 10, SpaceReader.Solve, ct)),
                new TestCaseDescriptor(_Suite, "SmallBoards", "Trying every order of the things finds one for each small board", async ct =>
                {
                    List<CaseInstance> cases = (await HardCases.Make(_Space, 90, 77, ct).ConfigureAwait(false)).Where(c => c.Parameters["scenario"] == "board" && Int32.Parse(c.Parameters["level"], CultureInfo.InvariantCulture) < 3).ToList();
                    CoreAssert.True(cases.Count > 8, "small boards");
                    // Nine things have 362,880 orders, so a few of these boards are enough.
                    foreach (CaseInstance c in cases.Where(c => c.Parameters["level"] == "1").Concat(cases.Where(c => c.Parameters["level"] == "2").Take(2))) CoreAssert.Equal(1, SpaceReader.BoardOrders(HardCases.Prompt(c)), c.CaseId);
                }),
                new TestCaseDescriptor(_Suite, "Mistakes", "Checking each step finds the first wrong one, or none", ct => Compare(_Mistake, 150, 10, MistakeReader.Solve, ct)),
                new TestCaseDescriptor(_Suite, "Repairs", "Undoing the mistakes in every place where they fit leaves one table", ct => Compare(_Repair, 60, 10, RepairReader.Solve, ct)),
                new TestCaseDescriptor(_Suite, "Guesses", "Fixed answers, the first or last thing named and copies of the prompt are almost never right", GuessesAsync),
                new TestCaseDescriptor(_Suite, "Chains", "Some chains are right, some have a second mistake, and mistakes come at every place", ChainsAsync),
                new TestCaseDescriptor(_Suite, "Forms", "Right answers in other forms pass, and near misses fail", FormsAsync),
                new TestCaseDescriptor(_Suite, "Size", "Prompts leave room for the reply, and harder levels have more to do", async ct =>
                {
                    foreach (CaseInstance c in await HardCases.Make(_Links, 30, 3, ct).ConfigureAwait(false))
                    {
                        int tokens = HardCases.Prompt(c).Length / 4;
                        int wanted = Int32.Parse(c.Parameters["tokens"], CultureInfo.InvariantCulture);
                        CoreAssert.True(tokens > wanted * 9 / 10 && tokens < wanted * 11 / 10 && tokens < 30000, c.CaseId + " has about " + tokens + " tokens, " + wanted + " wanted");
                    }
                    foreach (string id in new string[] { _Space, _Mistake, _Repair })
                    {
                        List<CaseInstance> cases = await HardCases.Make(id, 75, 3, ct).ConfigureAwait(false);
                        List<double> lengths = cases.GroupBy(c => c.Parameters["level"]).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Average(c => HardCases.Prompt(c).Length)).ToList();
                        CoreAssert.True(lengths.Zip(lengths.Skip(1)).All(p => p.First < p.Second) && lengths[^1] < 8000, id + " lengths " + String.Join(" ", lengths));
                    }
                })
            });
        }

        private static async Task Compare(string id, int variants, int seeds, Func<string, string> solve, CancellationToken token)
        {
            for (int seed = 1; seed <= seeds; seed++)
            {
                HashSet<string> prompts = new HashSet<string>(StringComparer.Ordinal);
                foreach (CaseInstance c in await HardCases.Make(id, variants, seed * 37, token).ConfigureAwait(false))
                {
                    CoreAssert.Equal(solve(HardCases.Prompt(c)), HardCases.Key(c), c.CaseId + " with seed " + seed * 37 + " " + String.Join(" ", c.Parameters.Values));
                    CoreAssert.True(prompts.Add(HardCases.Prompt(c)), c.CaseId + " with seed " + seed * 37 + " repeats a prompt");
                }
            }
        }

        private static async Task GuessesAsync(CancellationToken token)
        {
            Dictionary<string, List<CaseInstance>> cases = new Dictionary<string, List<CaseInstance>>(StringComparer.Ordinal);
            foreach (string id in new string[] { _Links, _Space, _Mistake, _Repair })
            {
                cases[id] = new List<CaseInstance>();
                for (int seed = 1; seed <= 4; seed++) cases[id].AddRange(await HardCases.Make(id, id == _Links ? 45 : 150, seed * 53, token).ConfigureAwait(false));
                // Always the answer that is right most often.
                double most = cases[id].GroupBy(HardCases.Key, StringComparer.Ordinal).Max(g => g.Count()) / (double)cases[id].Count;
                CoreAssert.True(most <= (id == _Mistake ? 0.18 : 0.03), id + ": the most frequent answer is right in " + most);
            }
            Share(cases[_Links], 0.06, "the first place", c => Places(c).First());
            Share(cases[_Links], 0.06, "the last place", c => Places(c).Last());
            Share(cases[_Links], 0.06, "the place named most often", c => Places(c).GroupBy(p => p, StringComparer.Ordinal).OrderByDescending(g => g.Count()).First().Key);
            Share(cases[_Space], 0.01, "the order of the list", c => HardCases.Prompt(c).StartsWith("A board", StringComparison.Ordinal) ? HardCases.One(HardCases.Prompt(c), "one of these things: (.*?)\\.") : "");
            Share(cases[_Space], 0.01, "the squares that are named", c => HardCases.Prompt(c).StartsWith("A sheet", StringComparison.Ordinal) ? String.Join(", ", Regex.Matches(HardCases.Prompt(c), "layers at (\\w+)", RegexOptions.CultureInvariant, HardCases.Timeout).Select(m => m.Groups[1].Value)) : "");
            Share(cases[_Mistake], 0.10, "the first step", c => "1");
            Share(cases[_Mistake], 0.10, "the last step", c => c.Parameters["steps"]);
            Share(cases[_Repair], 0, "the damaged column", c => c.Sessions[0].Turns[0].Hints["flaw.Guesser"].Split("ANSWER: ")[1]);
        }

        private static void Share(List<CaseInstance> cases, double most, string guess, Func<CaseInstance, string> answer)
        {
            double share = cases.Count(c => answer(c) == HardCases.Key(c)) / (double)cases.Count;
            CoreAssert.True(share <= most, cases[0].TemplateId + ": " + guess + " is right in " + share);
        }

        private static List<string> Places(CaseInstance c)
        {
            HashSet<string> places = HardCases.Check(c).Args!["options"].Split(',').ToHashSet(StringComparer.Ordinal);
            return Regex.Matches(HardCases.Prompt(c).Split("The notes mention direct buses")[0], "\\w+", RegexOptions.CultureInvariant, HardCases.Timeout).Select(m => m.Value).Where(places.Contains).ToList();
        }

        private static async Task ChainsAsync(CancellationToken token)
        {
            List<CaseInstance> cases = new List<CaseInstance>();
            for (int seed = 1; seed <= 6; seed++) cases.AddRange(await HardCases.Make(_Mistake, 150, seed * 7, token).ConfigureAwait(false));
            int none = cases.Count(c => HardCases.Key(c) == "NONE");
            CoreAssert.True(none > cases.Count / 12 && none < cases.Count / 5, none + " of " + cases.Count + " chains are right");
            int again = 0;
            foreach (IGrouping<string, CaseInstance> level in cases.GroupBy(c => c.Parameters["level"]))
            {
                int steps = Int32.Parse(level.First().Parameters["steps"], CultureInfo.InvariantCulture);
                CoreAssert.Equal(steps + 1, level.Select(HardCases.Key).Distinct().Count(), "answers on level " + level.Key);
                foreach (CaseInstance c in level)
                {
                    int wrong = MistakeReader.Wrong(HardCases.Prompt(c)).Count;
                    CoreAssert.True(wrong < 2 || Int32.Parse(level.Key, CultureInfo.InvariantCulture) > 3, c.CaseId + " has " + wrong + " wrong steps");
                    if (wrong > 1) again++;
                }
            }
            CoreAssert.True(again > 50, again + " chains have a second mistake");
        }

        private static async Task FormsAsync(CancellationToken token)
        {
            foreach (string id in new string[] { _Links, _Space, _Mistake, _Repair })
            {
                foreach (CaseInstance c in await HardCases.Make(id, 15, 19, token).ConfigureAwait(false))
                {
                    string key = HardCases.Key(c);
                    string[] parts = key.Split(", ");
                    string kind = HardCases.Check(c).Args!["kind"];
                    List<string> right = new List<string> { "**ANSWER: " + key + "**", "**ANSWER:** " + key, "answer: " + key.ToLowerInvariant(), "I first thought ANSWER: " + parts[0] + "x\n\nANSWER: " + key + ".", "ANSWER: [" + key + "]", "ANSWER: " + key.Replace(", ", ",", StringComparison.Ordinal), "ANSWER: \\boxed{" + key + "}", "ANSWER: `" + key + "`", key };
                    List<string> wrong = new List<string> { "ANSWER: ", "The answer is unclear.", "ANSWER: NOT DETERMINED" };
                    if (parts.Length > 1)
                    {
                        right.Add("ANSWER: " + String.Join(", ", parts.SkipLast(1)) + " and " + parts[^1]);
                        right.Add("ANSWER: " + String.Join(", ", parts.Select(p => "**" + p + "**")));
                        wrong.Add("ANSWER: " + String.Join(", ", parts.Skip(1)));
                        wrong.Add("ANSWER: " + String.Join(", ", parts.SkipLast(1)));
                        // A board has all of its things in the answer already.
                        string other = HardCases.Check(c).Args!["options"].Split(',').FirstOrDefault(o => !parts.Contains(o)) ?? parts[0];
                        if (kind == "sequence" || !parts.Contains(other)) wrong.Add("ANSWER: " + key + ", " + other);
                        if (!parts.Contains(other)) wrong.Add("ANSWER: " + String.Join(", ", parts.Skip(1).Prepend(other)));
                    }
                    if (kind == "set") right.Add("ANSWER: " + String.Join(", ", Enumerable.Reverse(parts)));
                    if (kind == "sequence")
                    {
                        right.Add("ANSWER: " + String.Join(" | ", parts));
                        right.Add("ANSWER: " + String.Join(", ", parts.Select((p, i) => (i + 1) + ". " + p)));
                        if (!parts.SequenceEqual(Enumerable.Reverse(parts))) wrong.Add("ANSWER: " + String.Join(", ", Enumerable.Reverse(parts)));
                    }
                    if (id == _Mistake)
                    {
                        right.Add(key == "NONE" ? "ANSWER: None" : "ANSWER: Step " + key);
                        wrong.Add(key == "NONE" ? "ANSWER: 1" : "ANSWER: NONE");
                        wrong.Add(key == "2" ? "ANSWER: 3" : "ANSWER: 2");
                        wrong.Add("ANSWER: 1, 2");
                    }
                    foreach (string r in right) CoreAssert.Equal(1.0, await HardCases.Score(c, r, token).ConfigureAwait(false), c.CaseId + " should pass: " + r);
                    foreach (string w in wrong) CoreAssert.Equal(0.0, await HardCases.Score(c, w, token).ConfigureAwait(false), c.CaseId + " should fail: " + w);
                }
            }
        }
    }
}
