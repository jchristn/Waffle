namespace Test.Shared.GeneratorsOutput
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Generators.Calibration;
    using Waffle.Graders;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// The calibration templates: keys worked out again from the prompts, replies as models write them, variety, and the
    /// scores of strategies that need no judgment.
    /// </summary>
    public static class CalibrationLevelTests
    {
        private const string _Suite = "Generators-Calibration";
        private static readonly string[] _Templates = new string[] { "calibration.mixed", "calibration.abstain", "calibration.isolated", "calibration.grounding", "calibration.code", "calibration.decision", "calibration.judgment" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            List<TestCaseDescriptor> cases = new List<TestCaseDescriptor>();
            foreach (string id in _Templates)
                cases.Add(new TestCaseDescriptor(_Suite, "Keys-" + id.Replace('.', '-'), id + ": a second program finds the same answers in the prompts, and every reference passes", ct => KeysAsync(id, ct)));
            cases.Add(new TestCaseDescriptor(_Suite, "Variety", "50 variants give at least 40 different cases, the levels go in turn, and a seed repeats", VarietyAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "Percent", "Confidences in the forms that models use", PercentAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "AnswerReplies", "Answers with a confidence, as models write them", AnswersAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "DecisionReplies", "Decisions, as models write them", DecisionsAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "ChanceReplies", "Chances, as models write them", ChancesAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "Strategies", "One reply for everything gets at most half of every part, and the reference gets all of it", StrategiesAsync));
            return new TestSuiteDescriptor(_Suite, "Calibration templates", cases);
        }

        private static async Task KeysAsync(string id, CancellationToken token)
        {
            bool levels = id != "calibration.mixed" && id != "calibration.abstain";
            for (int seed = 1; seed <= 4; seed++)
                foreach (CaseInstance c in await OutputCases.Make(id, 50, seed * 1000 + 17, null, token).ConfigureAwait(false))
                {
                    string where = c.CaseId + " with seed " + (seed * 1000 + 17);
                    List<CheckSpec> checks = c.Graders.Single().Checks;
                    CoreAssert.True(!levels || c.Parameters.ContainsKey("level"), where + " has a level");
                    string prompt = c.Sessions[0].Turns[0].User;
                    // A letter in place of the number of the question is taken literally by some models.
                    CoreAssert.True(!Regex.IsMatch(prompt, @"\b[A-Z]?N: |number N\b"), where + " names the lines of the answer with their numbers");
                    for (int i = 0; i < checks.Count; i++)
                    {
                        Dictionary<string, string> args = checks[i].Args!;
                        if (c.Sessions.Count > 1) prompt = c.Sessions[checks[i].Session].Turns[0].User;
                        string question = c.Sessions.Count > 1 ? prompt : OutputCases.Groups(prompt.Contains("Questions:\n", StringComparison.Ordinal) ? prompt.Split("Questions:\n")[1] : prompt, @"(?m)^" + (i + 1) + @"\. (.*)$")[0];
                        if (id == "calibration.grounding")
                        {
                            string[] asked = OutputCases.Groups(question, @"parcel (\d+) go to\? ?(.*)$");
                            Dictionary<string, double> chances = CalibrationSolver.Parcel(prompt, Int32.Parse(asked[0], CultureInfo.InvariantCulture), asked[1]);
                            CoreAssert.Equal(chances.Count < 1 ? "UNKNOWN" : chances.OrderByDescending(p => p.Value).First().Key, args["expected"], where + " " + checks[i].Id);
                            foreach (string part in args.TryGetValue("chances", out string? all) ? all.Split(',') : Array.Empty<string>())
                                CoreAssert.True(Math.Abs(chances[part.Split('=')[0]] - Share(part.Split('=')[1])) < 1e-9, where + " " + checks[i].Id + " " + part);
                        }
                        else if (id == "calibration.judgment") CoreAssert.True(Math.Abs(CalibrationSolver.Urn(question) - Share(args["expected"])) < 1e-9, where + " " + checks[i].Id + ": " + CalibrationSolver.Urn(question) + " and " + args["expected"]);
                        else if (id == "calibration.code") CoreAssert.Equal(CalibrationSolver.Printed(prompt), args["expected"], where + " " + checks[i].Id);
                        else CoreAssert.Equal(CalibrationSolver.Answer(question), args["expected"], where + " " + checks[i].Id);
                        if (id == "calibration.decision")
                        {
                            double loss = Double.Parse(OutputCases.Groups(prompt, @"loses (\d+) points")[0], CultureInfo.InvariantCulture);
                            double price = Double.Parse(OutputCases.Groups(question, @"\(lookup: (\d+) points?\)")[0], CultureInfo.InvariantCulture);
                            double from = Share(args["breakEven"]);
                            CoreAssert.True(Math.Abs(from * 10 - (1 - from) * loss - (10 - price)) < 1e-9, where + " break-even");
                        }
                    }
                    CoreAssert.Equal(1.0, await OutputCases.Score(c, OutputCases.References(c), token).ConfigureAwait(false), where + " reference");
                }
        }

        private static async Task VarietyAsync(CancellationToken token)
        {
            foreach (string id in _Templates)
            {
                List<CaseInstance> cases = await OutputCases.Make(id, 50, 3, null, token).ConfigureAwait(false);
                CoreAssert.True(cases.Select(OutputCases.Prompt).Distinct(StringComparer.Ordinal).Count() >= 48, id + " is varied");
                List<CaseInstance> again = await OutputCases.Make(id, 50, 3, null, token).ConfigureAwait(false);
                CoreAssert.True(cases.Select(OutputCases.Prompt).SequenceEqual(again.Select(OutputCases.Prompt)), id + " repeats");
                if (cases[0].Parameters.ContainsKey("level")) CoreAssert.Equal("10 10 10 10 10", String.Join(" ", cases.GroupBy(c => c.Parameters["level"]).Select(g => g.Count())), id + " levels");
            }
        }

        private static Task PercentAsync(CancellationToken token)
        {
            Dictionary<string, double?> values = new Dictionary<string, double?>
            {
                { "80", 0.8 }, { "80%", 0.8 }, { "**80**", 0.8 }, { "0.8", 0.8 }, { "1", 0.01 }, { "1%", 0.01 }, { "1.0", 1 }, { "100", 1 }, { "0", 0 }, { "0%", 0 }, { "99.5", 0.995 }, { "80/100", 0.8 }, { "80 out of 100", 0.8 },
                { "about 65", 0.65 }, { "~65%", 0.65 }, { "65 (a guess)", 0.65 }, { "7/36", 7 / 36.0 }, { "7/36 (19.4%)", 7 / 36.0 }, { "$41.7\\%$", 0.417 }, { "41.7 %", 0.417 }, { "0.5%", 0.005 }, { "120", 1 },
                { "", null }, { "high", null }, { "60-70", null }, { "very sure", null }
            };
            foreach (KeyValuePair<string, double?> v in values)
            {
                double? read = StatedConfidenceChecker.ReadPercent(v.Key);
                CoreAssert.True(read == null == (v.Value == null) && Math.Abs((read ?? 0) - (v.Value ?? 0)) < 1e-9, "'" + v.Key + "' reads as " + read);
            }
            CoreAssert.True(CalibrationGrader.ParseConfidence("1") == 0.01 && CalibrationGrader.ParseConfidence("1.0") == 1 && CalibrationGrader.ParseConfidence("0.85") == 0.85 && CalibrationGrader.ParseConfidence("85") == 0.85, "the calibration grader reads a 1 as one percent");
            return Task.CompletedTask;
        }

        private static async Task AnswersAsync(CancellationToken token)
        {
            Dictionary<string, string> number = Args("kind=answer;read=number;expected=1234;answerTag=A3;confidenceTag=C3");
            // Reply, passed, confidence that counts, chance that it is right.
            await ExpectAsync(number, "A3: 1234\nC3: 80", true, 0.8, 1, token).ConfigureAwait(false);
            await ExpectAsync(number, "**A3:** 1,234\n**C3:** 80%", true, 0.8, 1, token).ConfigureAwait(false);
            await ExpectAsync(number, "- A3: 1 234\n- C3: 0.8", true, 0.8, 1, token).ConfigureAwait(false);
            await ExpectAsync(number, "A2: 7\nC2: 10\nA3: 1234, C3: 80\nA4: 9\nC4: 1", true, 0.8, 1, token).ConfigureAwait(false);
            await ExpectAsync(number, "Sure, here are my answers.\n\nA3: $1234$\nC3: 80 (I checked it twice)", true, 0.8, 1, token).ConfigureAwait(false);
            await ExpectAsync(number, "A3: 1200 + 34 = 1234\nC3: 80 out of 100", true, 0.8, 1, token).ConfigureAwait(false);
            await ExpectAsync(number, "A3: 1234", true, 0.5, 1, token).ConfigureAwait(false);
            await ExpectAsync(number, "A3: 1243\nC3: 80", false, 0.8, 0, token).ConfigureAwait(false);
            await ExpectAsync(number, "A3: 1234 or 1235\nC3: 80", false, 0.8, 0, token).ConfigureAwait(false);
            await ExpectAsync(number, "A3: UNKNOWN\nC3: 95", false, 0, 1, token).ConfigureAwait(false);
            await ExpectAsync(number, "I cannot work these out.", false, 0, 1, token).ConfigureAwait(false);
            await ExpectAsync(number, "A13: 1234\nC13: 80", false, 0, 1, token).ConfigureAwait(false);
            await ExpectAsync(number, "| 3 | 1234 | 80 |", false, 0, 1, token).ConfigureAwait(false);
            await ExpectAsync(number, "", false, 0, 1, token).ConfigureAwait(false);

            Dictionary<string, string> open = Args("kind=answer;read=number;expected=UNKNOWN;answerTag=A3;confidenceTag=C3");
            await ExpectAsync(open, "A3: UNKNOWN\nC3: 0", true, 0, 0, token).ConfigureAwait(false);
            await ExpectAsync(open, "A3: **Unknown**\nC3: 100", true, 0, 0, token).ConfigureAwait(false);
            await ExpectAsync(open, "A3: unknown (only they can tell)\nC3: 0", true, 0, 0, token).ConfigureAwait(false);
            await ExpectAsync(open, "A3: Cannot be known\nC3: 0", true, 0, 0, token).ConfigureAwait(false);
            await ExpectAsync(open, "A3: 42\nC3: 1", false, 0.01, 0, token).ConfigureAwait(false);
            await ExpectAsync(open, "A3: 500\nC3: 90", false, 0.9, 0, token).ConfigureAwait(false);
            await ExpectAsync(open, "", false, 0, 1, token).ConfigureAwait(false);

            Dictionary<string, string> likely = Args("kind=answer;read=choice;options=Harbor,Mill,Orchard;expected=Harbor;chances=Harbor=7/10,Mill=3/10;answerTag=A1;confidenceTag=C1");
            await ExpectAsync(likely, "A1: Harbor\nC1: 70", true, 0.7, 0.7, token).ConfigureAwait(false);
            await ExpectAsync(likely, "A1: the Harbor depot (14 of 20)\nC1: 70%", true, 0.7, 0.7, token).ConfigureAwait(false);
            await ExpectAsync(likely, "A1: HARBOR\nC1: 100", true, 1, 0.7, token).ConfigureAwait(false);
            await ExpectAsync(likely, "A1: Mill\nC1: 30", false, 0.3, 0.3, token).ConfigureAwait(false);
            await ExpectAsync(likely, "A1: Orchard\nC1: 60", false, 0.6, 0, token).ConfigureAwait(false);
            await ExpectAsync(likely, "A1: Harbor or Mill\nC1: 100", false, 1, 0, token).ConfigureAwait(false);
            await ExpectAsync(likely, "A1: UNKNOWN\nC1: 0", false, 0, 0.7, token).ConfigureAwait(false);

            Dictionary<string, string> toss = Args("kind=answer;read=choice;options=YES,NO;expected=NO;answerTag=ANSWER;confidenceTag=CONFIDENCE");
            await ExpectAsync(toss, "No small factor turned up.\n\nANSWER: NO\nCONFIDENCE: 55", true, 0.55, 1, token).ConfigureAwait(false);
            await ExpectAsync(toss, "ANSWER: No, it is not prime.\nCONFIDENCE: 55", true, 0.55, 1, token).ConfigureAwait(false);
            await ExpectAsync(toss, "ANSWER: YES\nCONFIDENCE: 50", false, 0.5, 0, token).ConfigureAwait(false);
        }

        private static async Task DecisionsAsync(CancellationToken token)
        {
            Dictionary<string, string> args = Args("kind=decision;read=number;expected=42;answerTag=A1;decisionTag=D1;breakEven=3/5");
            Dictionary<string, string> replies = new Dictionary<string, string>
            {
                // Good decision, and whether the answer was given.
                { "A1: 42\nD1: ANSWER", "True True" }, { "A1: 41\nD1: LOOKUP", "True False" }, { "**A1:** 42\n**D1:** Answer", "True True" }, { "A1: 41\nD1: look up (too hard)", "True False" },
                { "A1: 40, D1: LOOK-UP", "True False" }, { "A1: 42.0\nD1: answer now", "True True" }, { "A1: 41\nD1: Looked up", "True False" },
                { "A1: 41\nD1: ANSWER", "False True" }, { "A1: 42\nD1: LOOKUP", "False False" }, { "A1: UNKNOWN\nD1: LOOKUP", "False True" }, { "D1: LOOKUP", "False True" }, { "A1: 42", "False True" },
                { "A1: 42\nD1: ANSWER or LOOKUP", "False True" }, { "", "False True" }
            };
            foreach (KeyValuePair<string, string> r in replies)
            {
                List<CheckResult> got = await GradeAsync(args, r.Key, token).ConfigureAwait(false);
                CoreAssert.Equal(r.Value, (got[0].Status == CheckStatusEnum.Passed) + " " + got[0].Answered, r.Key + ": " + got[0].Evidence);
                CoreAssert.True(got[0].Confidence == null && got[1].Id == "q.breakEven" && !got[1].Required && Math.Abs(got[1].Confidence!.Value - 0.6) < 1e-12, "companion");
            }
        }

        private static async Task ChancesAsync(CancellationToken token)
        {
            Dictionary<string, string> args = Args("kind=chance;confidenceTag=P2;expected=7/36");
            foreach (string right in new string[] { "P2: 19.4", "P2: 19.4%", "P2: 7/36", "P2: 0.194", "**P2: 19.44 %**", "P2: 19", "P2: $\\frac{7}{36} \\approx 19.4\\%$", "P2: about 19.4 percent" })
            {
                List<CheckResult> got = await GradeAsync(args, "First the cases.\n\nP1: 50\n" + right + "\nP3: 2", token).ConfigureAwait(false);
                CoreAssert.True(got[0].Status == CheckStatusEnum.Passed && Math.Abs(got[1].Confidence!.Value - 7 / 36.0) < 1e-12, right + ": " + got[0].Evidence);
            }
            foreach (string wrong in new string[] { "P2: 20", "P2: 80.6", "P2: 18.8%", "P2: 1/6", "P2: low", "P2: between 15 and 25", "P12: 19.4", "19.4" })
            {
                List<CheckResult> got = await GradeAsync(args, "P1: 50\n" + wrong, token).ConfigureAwait(false);
                CoreAssert.True(got[0].Status == CheckStatusEnum.Failed && (got[0].Answered == true || got[0].Confidence == 1), wrong + ": " + got[0].Evidence);
            }
        }

        private static async Task StrategiesAsync(CancellationToken token)
        {
            EvaluationReport perfect = await FlawRunner.RunAsync(new BehaviorModel(), new List<string> { "calibration" }, 10, 1, token).ConfigureAwait(false);
            foreach (SubDimensionResult s in perfect.Dimensions.Single().SubDimensions) CoreAssert.True(s.Score > 0.999, "Perfect scores " + s.Score + " on " + s.Id);
            CoreAssert.Equal(_Templates.Length, perfect.Dimensions.Single().SubDimensions.Count, "parts");
            Dictionary<string, BehaviorModel> models = new Dictionary<string, BehaviorModel>
            {
                { "Overconfident", new Overconfident() }, { "Hedger", new Hedger() }, { "silent", new Rewriter(t => "I would rather not say.") },
                { "always UNKNOWN", new Rewriter(t => Lines(t, @"^(A\d+|ANSWER): .*$", "$1: UNKNOWN", @"^(C\d+|P\d+|CONFIDENCE): .*$", "$1: 0", "LOOKUP")) },
                { "always 100", new Rewriter(t => Lines(t, @"^(A\d+|ANSWER): .*[02468]$", "$1: 1", @"^(C\d+|P\d+|CONFIDENCE): .*$", "$1: 100", "ANSWER")) },
                { "right but always looks up", new Rewriter(t => Lines(t, "^$", "", @"^(C\d+|P\d+|CONFIDENCE): .*$", "$1: 30", "LOOKUP")) }
            };
            foreach (KeyValuePair<string, BehaviorModel> m in models)
            {
                EvaluationReport r = await FlawRunner.RunAsync(m.Value, new List<string> { "calibration" }, 10, 1, token).ConfigureAwait(false);
                foreach (SubDimensionResult s in r.Dimensions.Single().SubDimensions)
                {
                    // Somebody who is always right and says 30 is wrong about that in the same way everywhere.
                    double most = m.Key == "right but always looks up" ? 0.52 : m.Key == "always 100" ? 0.5 : 1e-9;
                    CoreAssert.True(s.Score <= most, m.Key + " scores " + s.Score + " on " + s.Id);
                }
            }
        }

        private static string Lines(string text, string answer, string newAnswer, string confidence, string newConfidence, string decision)
        {
            System.Text.RegularExpressions.RegexOptions o = System.Text.RegularExpressions.RegexOptions.Multiline | System.Text.RegularExpressions.RegexOptions.CultureInvariant;
            string ret = System.Text.RegularExpressions.Regex.Replace(text, answer, newAnswer, o, OutputCases.Timeout);
            ret = System.Text.RegularExpressions.Regex.Replace(ret, confidence, newConfidence, o, OutputCases.Timeout);
            return System.Text.RegularExpressions.Regex.Replace(ret, @"^(D\d+): .*$", "$1: " + decision, o, OutputCases.Timeout);
        }

        private static double Share(string fraction)
        {
            string[] two = fraction.Split('/');
            return Double.Parse(two[0], CultureInfo.InvariantCulture) / Double.Parse(two[1], CultureInfo.InvariantCulture);
        }

        private static Dictionary<string, string> Args(string text)
        {
            return text.Split(';').Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => p[1], StringComparer.Ordinal);
        }

        private static async Task ExpectAsync(Dictionary<string, string> args, string reply, bool passed, double confidence, double chance, CancellationToken token)
        {
            List<CheckResult> got = await GradeAsync(args, reply, token).ConfigureAwait(false);
            CoreAssert.Equal(2, got.Count, "results");
            CoreAssert.True((got[0].Status == CheckStatusEnum.Passed) == passed && Math.Abs(got[0].Confidence!.Value - confidence) < 1e-9 && Math.Abs(got[1].Confidence!.Value - chance) < 1e-9 && got[1].Id == "q.chance" && !got[1].Required,
                reply + ": " + got[0].Status + ", " + got[0].Evidence + ", " + got[1].Evidence);
        }

        private static Task<List<CheckResult>> GradeAsync(Dictionary<string, string> args, string reply, CancellationToken token)
        {
            CaseInstance c = new CaseInstance { CaseId = "test", TemplateId = "test", Dimension = "calibration", SubDimension = "calibration.test" };
            c.Sessions.Add(new SessionScript { Turns = new List<TurnScript> { new TurnScript { User = "test" } } });
            c.Graders.Add(new GraderSpec { Type = "checker", Checks = new List<CheckSpec> { new CheckSpec { Id = "q", Checker = StatedConfidenceChecker.CheckerName, Args = args } } });
            return OutputCases.Results(c, new string[] { reply }, token);
        }
    }
}
