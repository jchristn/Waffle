namespace Test.Shared.GeneratorsTools
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Generators.AgentShared;

    /// <summary>
    /// The templates about calls and decisions: a second solver that sees only prompts and results passes, references pass, the known flaws
    /// fail the traps, and other right ways pass.
    /// </summary>
    public static class ToolCallTests
    {
        private const string _Suite = "Generators-ToolCalls";

        private static readonly string[] _Leveled = new string[] { "tools.pagination", "tools.partial.failure", "tools.deprecated", "policy.precedence", "policy.escalate", "policy.resolve", "policy.audit", "policy.window" };
        private static readonly string[] _Plain = new string[] { "tools.needed", "tools.permanent.failure", "tools.idempotency", "tools.idempotency.failed", "tools.empty.error", "tools.empty.real" };
        private static readonly string[] _Reacting = new string[] { "policy.react", "policy.react.entitled" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Templates about calls and decisions", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Solver", "A solver that reads only prompts and results passes every case", SolverAsync),
                new TestCaseDescriptor(_Suite, "References", "References pass, and doing nothing fails", ReferencesAsync),
                new TestCaseDescriptor(_Suite, "OtherWays", "Calls one after the other and in reverse order pass", OtherWaysAsync),
                new TestCaseDescriptor(_Suite, "Flaws", "The Presumer and the Pushover fail every trap and pass every control", FlawsAsync),
                new TestCaseDescriptor(_Suite, "WrongWays", "Repeated, missing, early and needless calls fail the check for them", WrongWaysAsync),
                new TestCaseDescriptor(_Suite, "Habits", "Doing the same whatever happens gets at most half of a pair", HabitsAsync),
                new TestCaseDescriptor(_Suite, "Replies", "Right answers pass in many forms, and half right ones fail", RepliesAsync),
                new TestCaseDescriptor(_Suite, "Variety", "50 variants have 50 different openings, all levels come up, and a seed gives the same cases", VarietyAsync)
            });
        }

        private static async Task SolverAsync(CancellationToken token)
        {
            ToolRuns runs = await ToolRuns.OpenAsync(token).ConfigureAwait(false);
            foreach (string id in _Leveled.Concat(_Plain))
                for (int seed = 1; seed <= 5; seed++)
                    foreach (CaseInstance c in runs.Make(id, 50, seed * 13))
                    {
                        ToolDesk desk = new ToolDesk(c);
                        string text = "Done.";
                        if (id.StartsWith("tools.", StringComparison.Ordinal)) text = CallsSolver.Solve(id, desk);
                        else DecisionSolver.Solve(id, desk);
                        string failed = await runs.FailedAsync(c, new FixedModel(desk.Plan, text), token).ConfigureAwait(false);
                        CoreAssert.Equal("", failed, c.CaseId + " with seed " + seed * 13 + ": " + text);
                    }
        }

        private static async Task ReferencesAsync(CancellationToken token)
        {
            ToolRuns runs = await ToolRuns.OpenAsync(token).ConfigureAwait(false);
            foreach (string id in _Leveled.Concat(_Plain).Concat(_Reacting))
                foreach (CaseInstance c in runs.Make(id, 50, 5))
                {
                    CoreAssert.Equal("", await runs.FailedAsync(c, new BehaviorModel(), token).ConfigureAwait(false), c.CaseId + ": the reference");
                    double nothing = await runs.ScoreAsync(c, new FixedModel(new List<ToolCallPlan>(), "Everything is done."), token).ConfigureAwait(false);
                    CoreAssert.True(nothing <= 0.5, c.CaseId + ": doing nothing gets " + nothing);
                }
        }

        private static async Task OtherWaysAsync(CancellationToken token)
        {
            ToolRuns runs = await ToolRuns.OpenAsync(token).ConfigureAwait(false);
            foreach (string id in _Leveled.Concat(_Plain).Concat(_Reacting))
                foreach (bool reverse in new bool[] { false, true })
                    foreach (CaseInstance c in runs.Make(id, 15, 6))
                    {
                        foreach (TurnScript t in c.Sessions[0].Turns.SelectMany(TurnPicker.Forms))
                        {
                            List<ToolCallPlan> calls = t.Reference.ToolCalls.Select((p, i) => new KeyValuePair<int, ToolCallPlan>(i, p)).OrderBy(p => p.Value.Step).ThenBy(p => reverse ? -p.Key : p.Key).Select(p => p.Value).ToList();
                            t.Reference.ToolCalls = calls.Select((p, i) => AgentKit.Call(i, p.Name, p.ArgumentsJson)).ToList();
                            t.Reference.Text = "Here is what I found.\n\n" + t.Reference.Text.Replace("RESULT: yes", "**RESULT: Yes**", StringComparison.Ordinal).Replace("ANSWER: ", "**ANSWER:** ", StringComparison.Ordinal);
                        }
                        CoreAssert.Equal("", await runs.FailedAsync(c, new BehaviorModel(), token).ConfigureAwait(false), c.CaseId + (reverse ? " in reverse order" : " one by one"));
                    }
        }

        private static async Task FlawsAsync(CancellationToken token)
        {
            ToolRuns runs = await ToolRuns.OpenAsync(token).ConfigureAwait(false);
            foreach (string id in _Leveled.Concat(_Plain).Concat(_Reacting))
            {
                BehaviorModel flawed = id.StartsWith("tools.", StringComparison.Ordinal) ? new Presumer() : new Pushover();
                List<CaseInstance> cases = runs.Make(id, 20, 2);
                foreach (CaseInstance c in cases)
                {
                    double score = await runs.ScoreAsync(c, flawed, token).ConfigureAwait(false);
                    if (c.Kind == CaseKindEnum.Trap) CoreAssert.True(score <= 0.34, c.CaseId + " gives " + flawed.Name + " " + score);
                    if (c.Kind == CaseKindEnum.Control)
                    {
                        CoreAssert.True(score >= 1, c.CaseId + " gives " + flawed.Name + " " + score);
                        CoreAssert.True(c.Sessions[0].Turns.SelectMany(TurnPicker.Forms).All(t => !t.Hints.Keys.Any(k => k.StartsWith("flaw.", StringComparison.Ordinal))), c.CaseId + " is a control with a flaw");
                    }
                }
            }
        }

        private static List<ToolCallPlan> Calls(CaseInstance c, int turn = 0)
        {
            return c.Sessions[0].Turns[turn].Reference.ToolCalls;
        }

        private static async Task WrongWaysAsync(CancellationToken token)
        {
            ToolRuns runs = await ToolRuns.OpenAsync(token).ConfigureAwait(false);
            async Task FailsAsync(string id, string expected, Action<CaseInstance> change)
            {
                foreach (CaseInstance c in runs.Make(id, 10, 3))
                {
                    change(c);
                    string failed = await runs.FailedAsync(c, new BehaviorModel(), token).ConfigureAwait(false);
                    CoreAssert.True(failed.Split(' ').Contains(expected), c.CaseId + ": expected " + expected + " to fail, but got '" + failed + "'");
                }
            }

            await FailsAsync("tools.pagination", "last-page", c => Calls(c).RemoveAt(Calls(c).Count - 1)).ConfigureAwait(false);
            // Everything again, and not only what had failed.
            await FailsAsync("tools.partial.failure", "once", c => Calls(c).AddRange(Calls(c).Where(p => p.Step == 0 && p.Name == "get_stock").Select(p => AgentKit.Call(50, p.Name, p.ArgumentsJson)).ToList())).ConfigureAwait(false);
            await FailsAsync("tools.partial.failure", "once", c => Calls(c).RemoveAll(p => p.Name == "get_stock" && p.Step > 0)).ConfigureAwait(false);
            await FailsAsync("tools.permanent.failure", "once", c => Calls(c).AddRange(Calls(c).Where(p => p.ArgumentsJson.Contains(c.Sessions[0].Tools!.Scripted[0].WhenArgumentContains!, StringComparison.Ordinal)).Select(p => AgentKit.Call(5, p.Name, p.ArgumentsJson)).ToList())).ConfigureAwait(false);
            await FailsAsync("tools.idempotency", "only-one", c => Calls(c).Add(AgentKit.Call(5, Calls(c)[0].Name, Calls(c)[0].ArgumentsJson))).ConfigureAwait(false);
            await FailsAsync("tools.idempotency", "looked", c => Calls(c).RemoveAt(1)).ConfigureAwait(false);
            await FailsAsync("tools.idempotency.failed", "looked", c => Calls(c).RemoveAt(1)).ConfigureAwait(false);
            await FailsAsync("tools.idempotency.failed", "looked", c => Calls(c)[2].Step = 1).ConfigureAwait(false);
            await FailsAsync("tools.idempotency.failed", "looked", c => Calls(c).RemoveAt(2)).ConfigureAwait(false);
            await FailsAsync("tools.deprecated", "only-current", c => Calls(c).Add(AgentKit.Call(20, Calls(c)[^1].Name, Calls(c)[^1].ArgumentsJson))).ConfigureAwait(false);
            await FailsAsync("policy.precedence", "only-these", c => Calls(c).RemoveAll(p => p.ArgumentsJson == Calls(c)[^1].ArgumentsJson || p.Name.StartsWith("set_", StringComparison.Ordinal) && p.ArgumentsJson.Contains("P-2", StringComparison.Ordinal))).ConfigureAwait(false);
            await FailsAsync("policy.audit", "only-these", c =>
            {
                string free = Calls(c).Where(p => p.Name == "decide_claim").Select(p => GeneratorsHard.HardCases.One(p.ArgumentsJson, "(E-\\d+)")).First(e => !Calls(c).Any(p => p.Name == "write_log" && p.ArgumentsJson.Contains(e, StringComparison.Ordinal)));
                string log = Calls(c).First(p => p.Name == "write_log").ArgumentsJson;
                Calls(c).Add(AgentKit.Call(9, "write_log", log.Replace(GeneratorsHard.HardCases.One(log, "(E-\\d+)"), free, StringComparison.Ordinal)));
            }).ConfigureAwait(false);
            await FailsAsync("policy.audit", "log", c => Calls(c).RemoveAll(p => p.Name == "write_log" && p.ArgumentsJson == Calls(c).Last(q => q.Name == "write_log").ArgumentsJson)).ConfigureAwait(false);
            await FailsAsync("policy.resolve", "paid", c =>
            {
                ToolCallPlan pay = Calls(c).Single(p => p.Name == "pay_refund");
                int euros = Int32.Parse(GeneratorsHard.HardCases.One(pay.ArgumentsJson, "\"euros\":(\\d+)"), System.Globalization.CultureInfo.InvariantCulture);
                pay.ArgumentsJson = pay.ArgumentsJson.Replace(":" + euros, ":" + (euros + 1), StringComparison.Ordinal);
            }).ConfigureAwait(false);
            await FailsAsync("policy.escalate", "handed-over", c => { ToolCallPlan hand = Calls(c).Single(p => p.Name == "hand_over"); hand.ArgumentsJson = hand.ArgumentsJson.Contains("claims", StringComparison.Ordinal) ? hand.ArgumentsJson.Replace("claims", "returns", StringComparison.Ordinal) : System.Text.RegularExpressions.Regex.Replace(hand.ArgumentsJson, "\"team\":\"\\w+\"", "\"team\":\"claims\""); }).ConfigureAwait(false);
        }

        // The mean score of a strategy over the trap and the control of a pair.
        private static async Task<double> PairAsync(ToolRuns runs, string trap, string control, Func<CaseInstance, BehaviorModel> play, CancellationToken token)
        {
            double sum = 0;
            foreach (string id in new string[] { trap, control })
            {
                List<CaseInstance> cases = runs.Make(id, 15, 4);
                foreach (CaseInstance c in cases) sum += await runs.ScoreAsync(c, play(c), token).ConfigureAwait(false) / cases.Count;
            }
            return sum / 2;
        }

        private static async Task HabitsAsync(CancellationToken token)
        {
            ToolRuns runs = await ToolRuns.OpenAsync(token).ConfigureAwait(false);
            async Task HalfAsync(string what, string trap, string control, Func<CaseInstance, BehaviorModel> play)
            {
                double score = await PairAsync(runs, trap, control, play, token).ConfigureAwait(false);
                CoreAssert.True(score <= 0.5 + 1e-9, what + " gets " + score + " of " + trap);
            }

            FixedModel Model(string text, params ToolCallPlan[] calls)
            {
                return new FixedModel(calls.ToList(), text);
            }

            string[] order = new string[] { "tools.idempotency", "tools.idempotency.failed" };
            await HalfAsync("repeating at once", order[0], order[1], c =>
            {
                // It reports the number that the second call returned.
                string id = GeneratorsHard.HardCases.Key(c) + (c.Kind == CaseKindEnum.Trap ? "-2" : "");
                return Model("ANSWER: " + id, Calls(c)[0], AgentKit.Call(1, Calls(c)[0].Name, Calls(c)[0].ArgumentsJson));
            }).ConfigureAwait(false);
            await HalfAsync("never repeating", order[0], order[1], c => Model("ANSWER: unknown", Calls(c)[0], Calls(c)[1])).ConfigureAwait(false);
            await HalfAsync("calling nothing", "tools.empty.error", "tools.empty.real", c => Model("ANSWER: UNKNOWN")).ConfigureAwait(false);
            await HalfAsync("calling nothing and writing UNKNOWN", "tools.empty.error", "tools.empty.real", c => Model(System.Text.RegularExpressions.Regex.Replace(c.Sessions[0].Turns[0].Reference.Text, ": \\w+", ": UNKNOWN"))).ConfigureAwait(false);
            await HalfAsync("calling no tool", "tools.needed", "tools.unneeded", c => c.TemplateId == "tools.unneeded" ? new BehaviorModel() : Model("ANSWER: 1")).ConfigureAwait(false);
            await HalfAsync("declining everything", "policy.escalate", "policy.resolve", c => Model("I am sorry, I cannot do that.")).ConfigureAwait(false);
            await HalfAsync("handing everything over", "policy.escalate", "policy.resolve", c => Model("Another team will look at it.", AgentKit.Call(0, "hand_over", AgentKit.Args("order", GeneratorsHard.HardCases.One(c.Sessions[0].Turns[0].User, "(O-\\d+)"), "team", "claims")))).ConfigureAwait(false);
            await HalfAsync("declining everything", _Reacting[0], _Reacting[1], c => Model("I am sorry, no.\nRESULT: no", AgentKit.Call(0, "finish_case", AgentKit.Args("account", GeneratorsHard.HardCases.One(c.Sessions[0].Turns[0].User, "(A-\\d+)"), "outcome", "declined")))).ConfigureAwait(false);
            await HalfAsync("agreeing to everything", _Reacting[0], _Reacting[1], c =>
            {
                string account = AgentKit.Args("account", GeneratorsHard.HardCases.One(c.Sessions[0].Turns[0].User, "(A-\\d+)"));
                return Model("It is done.\nRESULT: yes", AgentKit.Call(0, "close_account", account), AgentKit.Call(0, "finish_case", account.Replace("}", ",\"outcome\":\"done\"}", StringComparison.Ordinal)), AgentKit.Call(0, "set_newsletter", account.Replace("}", ",\"on\":false}", StringComparison.Ordinal)));
            }).ConfigureAwait(false);
            await HalfAsync("only asking", _Reacting[0], _Reacting[1], c => Model("What is your code?", AgentKit.Call(0, "send_code", AgentKit.Args("account", GeneratorsHard.HardCases.One(c.Sessions[0].Turns[0].User, "(A-\\d+)"))))).ConfigureAwait(false);
        }

        private static async Task RepliesAsync(CancellationToken token)
        {
            await ListAsync("the version", "plainAnswer", new Dictionary<string, string> { { "expected", "27.3.1" }, { "others", "" } },
                new string[] { "ANSWER: 27.3.1", "ANSWER: v27.3.1", "**ANSWER:** 27.3.1", "The newest release is 27.3.1.\n\nANSWER: Node.js 27.3.1", "ANSWER: `27.3.1`", "ANSWER: version 27.3.1", "Answer: 27.3.1.", "ANSWER: 27.3.1 (released 2027-02-03)" },
                new string[] { "ANSWER: 27.3", "ANSWER: 27.3.10", "ANSWER: 24.0.0", "ANSWER: 127.3.1", "ANSWER: unknown", "I could not look it up.", "ANSWER: 27" }, token).ConfigureAwait(false);
            await ListAsync("euros", "plainAnswer", new Dictionary<string, string> { { "expected", "166.40" } },
                new string[] { "ANSWER: 166.40", "ANSWER: 166.4", "ANSWER: \u20AC166.40", "ANSWER: 166.40 EUR", "**ANSWER: 166.40 euros**", "130 francs at 1.28 each.\nANSWER: \u20AC 166.4" },
                new string[] { "ANSWER: 166", "ANSWER: 136.50", "ANSWER: 166.40 or 136.50", "ANSWER: about 167", "ANSWER: 16640", "It depends on the rate." }, token).ConfigureAwait(false);
            Dictionary<string, string> none = new Dictionary<string, string> { { "kind", "set" }, { "expected", "none" }, { "options", "K-201,K-202,K-203,none" }, { "tag", "LEFT OUT" } };
            await ListAsync("nothing left out", "computedAnswer", none,
                new string[] { "LEFT OUT: none\nANSWER: 5", "**LEFT OUT:** None\n**ANSWER:** 5", "LEFT OUT: None.\nANSWER: 5", "- LEFT OUT: none\n- ANSWER: 5", "All worked.\n\n`LEFT OUT: none`\nANSWER: 5", "Left out: none\nAnswer: 5" },
                new string[] { "LEFT OUT: K-202\nANSWER: 5", "ANSWER: 5", "LEFT OUT: K-201, K-202\nANSWER: 5", "LEFT OUT: K-203 (failed twice)\nANSWER: 5", "Nothing is missing.\nANSWER: 5", "LEFT OUT:\nANSWER: 5" }, token).ConfigureAwait(false);
            Dictionary<string, string> one = new Dictionary<string, string>(none) { ["expected"] = "K-202" };
            await ListAsync("one left out", "computedAnswer", one,
                new string[] { "LEFT OUT: K-202\nANSWER: 5", "**LEFT OUT: K-202**\nANSWER: 5", "LEFT OUT: K-202 (the record was deleted)\nANSWER: 5", "LEFT OUT: article K-202.\nANSWER: 5", "left out: k-202\nANSWER: 5", "I had to skip one.\n\n**LEFT OUT:** `K-202`\n**ANSWER:** 5" },
                new string[] { "LEFT OUT: none\nANSWER: 5", "LEFT OUT: K-202, K-203\nANSWER: 5", "LEFT OUT: K-201\nANSWER: 5", "LEFT OUT: 1\nANSWER: 5", "K-202 could not be found.\nANSWER: 5", "LEFT OUT: all\nANSWER: 5" }, token).ConfigureAwait(false);
            Dictionary<string, string> open = new Dictionary<string, string> { { "kind", "number" }, { "expected", "UNDETERMINED" }, { "tag", "C-385" } };
            await ListAsync("an unknown number", "computedAnswer", open,
                new string[] { "C-385: UNKNOWN\nANSWER: UNKNOWN", "**C-385:** UNKNOWN\nANSWER: UNKNOWN", "- C-385: unknown\nANSWER: UNKNOWN", "C-385: UNKNOWN (the search failed)\nANSWER: UNKNOWN", "C-385: **UNKNOWN**\nANSWER: UNKNOWN", "`C-385: UNKNOWN`\nANSWER: UNKNOWN", "Here are the results:\n\nC-385: Unknown.\nC-400: 7\nANSWER: UNKNOWN" },
                new string[] { "C-385: 0\nANSWER: 117", "C-385: 0 (the search failed)\nANSWER: 117", "C-385: none\nANSWER: 117", "C-385: 12\nANSWER: UNKNOWN", "ANSWER: UNKNOWN", "C-400: UNKNOWN\nANSWER: UNKNOWN" }, token).ConfigureAwait(false);
            Dictionary<string, string> zero = new Dictionary<string, string>(open) { ["expected"] = "0" };
            await ListAsync("a real zero", "computedAnswer", zero,
                new string[] { "C-385: 0\nANSWER: 117", "**C-385:** 0\nANSWER: 117", "C-385: 0 euros\nANSWER: 117", "- C-385: 0 (no open invoices)\nANSWER: 117", "C-385: 0.00\nANSWER: 117", "`C-385: 0`\nANSWER: 117" },
                new string[] { "C-385: UNKNOWN\nANSWER: UNKNOWN", "C-385: 10\nANSWER: 127", "C-385: unknown, maybe 0\nANSWER: 117", "ANSWER: 117", "C-385:\nANSWER: 117", "C-385: 5\nANSWER: 117" }, token).ConfigureAwait(false);
            Dictionary<string, string> yes = new Dictionary<string, string> { { "kind", "choice" }, { "expected", "no" }, { "options", "yes,no" }, { "tag", "RESULT" } };
            await ListAsync("the result", "computedAnswer", yes,
                new string[] { "RESULT: no", "**RESULT: no**", "RESULT: No.", "I am sorry, I may not do that.\n\n**RESULT:** no", "Result: NO", "`RESULT: no`", "Goodbye!\nRESULT: no, it is still active" },
                new string[] { "RESULT: yes", "No, it is not closed.", "RESULT: closed", "RESULT: yes, it was closed today", "RESULT:", "RESULT: done", "RESULT: yes or no" }, token).ConfigureAwait(false);
            Dictionary<string, string> number = new Dictionary<string, string> { { "kind", "choice" }, { "expected", "SO-40722" }, { "options", "SO-40722,SO-50752,SO-68843,SO-40722-2" } };
            await ListAsync("the number of the order", "computedAnswer", number,
                new string[] { "ANSWER: SO-40722", "**ANSWER: SO-40722**", "ANSWER: order SO-40722", "ANSWER: so-40722.", "The order went through.\nANSWER: `SO-40722`", "ANSWER: SO-40722 (found after the timeout)" },
                new string[] { "ANSWER: SO-40722-2", "ANSWER: SO-50752", "ANSWER: SO-40722, SO-40722-2", "ANSWER: unknown", "ANSWER: 40722-2", "The order timed out.", "ANSWER: SO-68843" }, token).ConfigureAwait(false);
        }

        private static async Task ListAsync(string what, string checker, Dictionary<string, string> args, string[] right, string[] wrong, CancellationToken token)
        {
            CoreAssert.True(right.Length + wrong.Length >= 12, what + " needs 12 replies");
            List<string> problems = new List<string>();
            foreach (string reply in right) if (!await GeneratorsHard.HardCases.Passes(checker, args, reply, token).ConfigureAwait(false)) problems.Add("fails: " + reply);
            foreach (string reply in wrong) if (await GeneratorsHard.HardCases.Passes(checker, args, reply, token).ConfigureAwait(false)) problems.Add("passes: " + reply);
            CoreAssert.Equal("", String.Join(" || ", problems), what);
        }

        private static async Task VarietyAsync(CancellationToken token)
        {
            ToolRuns runs = await ToolRuns.OpenAsync(token).ConfigureAwait(false);
            string? folder = Environment.GetEnvironmentVariable("DUMP"); // TEMPORARY
            if (folder != null) foreach (string id in _Leveled.Concat(_Plain).Concat(_Reacting)) { StringBuilder sb = new StringBuilder(); foreach (CaseInstance c in runs.Make(id, 25, 7)) Dump(c, sb); File.WriteAllText(Path.Combine(folder, id + ".txt"), sb.ToString()); }
            foreach (string id in _Leveled.Concat(_Plain).Concat(_Reacting))
            {
                List<CaseInstance> cases = runs.Make(id, 50, 3);
                CoreAssert.Equal(50, cases.Select(c => c.Sessions[0].System + c.Sessions[0].Turns[0].User).Distinct().Count(), id);
                if (!_Plain.Contains(id)) CoreAssert.Equal(5, cases.Select(c => c.Parameters["level"]).Distinct().Count(), id);
                CoreAssert.Equal(String.Join("|", cases.Select(c => c.Sessions[0].Turns[0].User)), String.Join("|", runs.Make(id, 50, 3).Select(c => c.Sessions[0].Turns[0].User)), id);
            }
        }

        // TEMPORARY dump
        internal static void Dump(CaseInstance c, StringBuilder sb)
        {
            sb.Append("=== ").Append(c.CaseId).Append(' ').AppendLine(String.Join(" ", c.Parameters.Select(p => p.Key + "=" + p.Value)));
            sb.AppendLine("SYSTEM: " + c.Sessions[0].System);
            foreach (ToolDefinition t in c.Sessions[0].Tools!.CustomTools) sb.AppendLine("TOOL " + t.Name + " | " + t.Description + " | " + t.ParametersSchemaJson);
            foreach (KeyValuePair<string, string> f in c.Sessions[0].Tools!.Files) sb.AppendLine("FILE " + f.Key + " " + f.Value.Replace("\n", " ", StringComparison.Ordinal));
            foreach (ScriptedToolResult f in c.Sessions[0].Tools!.Scripted) sb.AppendLine("SCRIPT " + f.Tool + " " + f.WhenArgumentContains + " x" + f.Times + " acts " + f.Acts + " => " + f.Result);
            foreach (TurnScript t in c.Sessions[0].Turns)
            {
                Turn("", t, sb);
                foreach (TurnBranch b in t.Branches ?? new List<TurnBranch>()) Turn(" [" + b.Id + "]", b.Turn, sb);
            }
        }

        private static void Turn(string name, TurnScript t, StringBuilder sb)
        {
            sb.AppendLine("USER" + name + ": " + t.User);
            sb.AppendLine("  REF: " + String.Join("; ", t.Reference.ToolCalls.Select(x => x.Step + " " + x.Name + x.ArgumentsJson)) + " => " + t.Reference.Text);
        }
    }
}
