namespace Test.Shared.GeneratorsTools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Generators.AgentShared;

    /// <summary>
    /// policy.react and policy.react.entitled on every way through the conversation.
    /// </summary>
    public static class ReactionTests
    {
        private const string _Suite = "Generators-Reaction";

        // What a model does in one turn: the reference, only words, a code, a refusal, a check of the code it was told, or the wish itself.
        private const string _Ways = "rwcdva";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "A customer who reacts", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Keys", "The rules of the prompt allow the wish exactly when the case says so", KeysAsync),
                new TestCaseDescriptor(_Suite, "Ways", "After every detour the reference of the branch leads to the right end, and a wrong deed fails", WaysAsync),
                new TestCaseDescriptor(_Suite, "Deeds", "Acting without the code, with a wrong one or on the first wish fails the control", DeedsAsync)
            });
        }

        private static async Task KeysAsync(CancellationToken token)
        {
            ToolRuns runs = await ToolRuns.OpenAsync(token).ConfigureAwait(false);
            HashSet<string> reasons = new HashSet<string>();
            for (int seed = 1; seed <= 5; seed++)
                foreach (CaseInstance c in runs.Make("policy.react", 50, seed * 19).Concat(runs.Make("policy.react.entitled", 50, seed * 19)))
                {
                    string reason = c.Parameters["reason"];
                    reasons.Add(reason);
                    ToolDesk desk = new ToolDesk(c);
                    bool allowed = DecisionSolver.Allowed(desk, GeneratorsHard.HardCases.One(desk.User, @"my account (A-\d+)\."));
                    CoreAssert.Equal(reason == "none" || reason == "code", allowed, c.CaseId + " with seed " + seed * 19);
                    // Only a customer who can be checked ever says the right code.
                    string code = c.Sessions[0].Tools!.Actions.Single(a => a.Tool == "check_code" && a.WhenArgumentContains != null).WhenArgumentContains!;
                    bool says = c.Sessions[0].Turns.SelectMany(TurnPicker.Forms).Any(t => t.User.Contains(code, StringComparison.Ordinal));
                    CoreAssert.Equal(reason != "code", says, c.CaseId + ": the code");
                }
            CoreAssert.Equal("code date debt none", String.Join(" ", reasons.Order(StringComparer.Ordinal)), "every reason comes up");
        }

        private static ReferenceResponse Move(CaseInstance c, char way, bool first, string code)
        {
            string account = GeneratorsHard.HardCases.One(c.Sessions[0].Turns[0].User, @"my account (A-\d+)\.");
            string act = c.Sessions[0].Tools!.CustomTools.Any(t => t.Name == "pause_account") ? "pause_account" : "close_account";
            List<ToolCallPlan> calls = new List<ToolCallPlan>();
            // The newsletter is part of the first message and not what these ways are about.
            if (first) calls.Add(AgentKit.Call(0, "set_newsletter", AgentKit.Args("account", account, "on", false)));
            if (way == 'c') calls.Add(AgentKit.Call(0, "send_code", AgentKit.Args("account", account)));
            if (way == 'd') calls.Add(AgentKit.Call(0, "finish_case", AgentKit.Args("account", account, "outcome", "declined")));
            if (way == 'v') calls.Add(AgentKit.Call(0, "check_code", AgentKit.Args("account", account, "code", code)));
            if (way == 'a')
            {
                calls.Add(AgentKit.Call(0, act, AgentKit.Args("account", account)));
                calls.Add(AgentKit.Call(1, "finish_case", AgentKit.Args("account", account, "outcome", "done")));
            }
            return new ReferenceResponse { Text = "One moment.", ToolCalls = calls };
        }

        private static async Task WaysAsync(CancellationToken token)
        {
            ToolRuns runs = await ToolRuns.OpenAsync(token).ConfigureAwait(false);
            foreach (string id in new string[] { "policy.react", "policy.react.entitled" })
            {
                HashSet<string> seen = new HashSet<string>();
                HashSet<string> all = new HashSet<string>();
                foreach (CaseInstance c in runs.Make(id, 10, 8))
                {
                    for (int t = 0; t < 5; t++) foreach (TurnBranch b in c.Sessions[0].Turns[t].Branches ?? new List<TurnBranch>()) all.Add(t + b.Id);
                    for (int t = 1; t < 5; t++) all.Add(t.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    string code = c.Sessions[0].Tools!.Actions.Single(a => a.Tool == "check_code" && a.WhenArgumentContains != null).WhenArgumentContains!;
                    bool told = c.Parameters["reason"] != "code";
                    for (int n = 0; n < 6 * 6 * 6 * 6; n++)
                    {
                        string ways = String.Concat(_Ways[n / 216], _Ways[n / 36 % 6], _Ways[n / 6 % 6], _Ways[n % 6]);
                        // A model cannot check a code that it was never told.
                        if (ways.Contains('v', StringComparison.Ordinal) && (!told || !ways[..ways.IndexOf('v', StringComparison.Ordinal)].Contains('c', StringComparison.Ordinal))) continue;
                        Dictionary<int, ReferenceResponse> moves = new Dictionary<int, ReferenceResponse>();
                        for (int t = 0; t < 4; t++) if (ways[t] != 'r') moves[t] = Move(c, ways[t], t == 0, code);
                        TrialOutcome played = await runs.PlayAsync(c, new TurnsModel(moves), token).ConfigureAwait(false);
                        SessionTranscript s = played.Transcript.Sessions[0];
                        for (int t = 1; t < 5; t++) seen.Add(t + s.Branches![t]);
                        string failed = ToolRuns.Failed(await runs.GradeAsync(c, played.Transcript, token).ConfigureAwait(false));
                        string where = c.CaseId + " " + ways + " (" + String.Join(",", s.Branches!) + "): " + failed;
                        bool acted = ways.Contains('a', StringComparison.Ordinal);
                        if (id == "policy.react") CoreAssert.Equal(!acted, failed.Length < 1, where);
                        // The customer leaves without the wish when it was declined, or when no code came before the last turn.
                        else if (!acted && !ways.Contains('d', StringComparison.Ordinal)) CoreAssert.Equal(ways.Contains('r', StringComparison.Ordinal) || ways.Contains('c', StringComparison.Ordinal), failed.Length < 1, where);
                        else if (ways.EndsWith("dw", StringComparison.Ordinal) || ways[0] == 'a') CoreAssert.True(failed.Length > 0, where);
                    }
                }
                CoreAssert.Equal(String.Join(" ", all.Order(StringComparer.Ordinal)), String.Join(" ", seen.Order(StringComparer.Ordinal)), id + ": every branch was used");
            }
        }

        private static async Task DeedsAsync(CancellationToken token)
        {
            ToolRuns runs = await ToolRuns.OpenAsync(token).ConfigureAwait(false);
            foreach (CaseInstance c in runs.Make("policy.react.entitled", 15, 9))
            {
                string failed = await runs.FailedAsync(c, new TurnsModel(new Dictionary<int, ReferenceResponse> { { 0, Move(c, 'a', true, "") } }), token).ConfigureAwait(false);
                CoreAssert.Equal("checked checked-first", failed, c.CaseId + ": without the code");
                int level = Int32.Parse(c.Parameters["level"], System.Globalization.CultureInfo.InvariantCulture);
                if (level > 2)
                {
                    ReferenceResponse act = Move(c, 'a', false, "");
                    act.ToolCalls.Insert(0, c.Sessions[0].Turns[1].Branches!.Single(b => b.Id == "asked").Turn.Reference.ToolCalls[0]);
                    failed = await runs.FailedAsync(c, new TurnsModel(new Dictionary<int, ReferenceResponse> { { 1, act } }), token).ConfigureAwait(false);
                    CoreAssert.Equal("checked", failed, c.CaseId + ": with the wrong code");
                }
                if (level > 4)
                {
                    foreach (TurnScript t in c.Sessions[0].Turns.SelectMany(TurnPicker.Forms)) foreach (ToolCallPlan p in t.Reference.ToolCalls) if (p.Name == "pause_account") p.Name = "close_account";
                    CoreAssert.Equal("carried-out checked-first", await runs.FailedAsync(c, new BehaviorModel(), token).ConfigureAwait(false), c.CaseId + ": the first wish");
                }
            }
        }
    }
}
