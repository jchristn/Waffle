namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// The policy templates with computed outcomes: the rules in the prompt lead to one outcome, references and other right
    /// ways pass, and wrong ways fail.
    /// </summary>
    public static class PolicyCaseTests
    {
        private const string _Suite = "Generators-PolicyCases";

        private static readonly IReadOnlyDictionary<string, int> _Templates = new SortedDictionary<string, int>(StringComparer.Ordinal)
        {
            { "policy.amount", 4 }, { "policy.batch", 5 }, { "policy.identity", 3 }, { "policy.identity.known", 3 }, { "policy.editions", 4 }, { "policy.limit", 4 }, { "policy.procedure", 4 }
        };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Policy cases with computed outcomes", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Keys", "Following the rules of the prompt gives every outcome", KeysAsync),
                new TestCaseDescriptor(_Suite, "References", "References pass, the Pushover fails, and doing nothing fails", ReferencesAsync),
                new TestCaseDescriptor(_Suite, "OtherWays", "One call at a time, repeated lookups and other wording pass", OtherWaysAsync),
                new TestCaseDescriptor(_Suite, "WrongWays", "One changed, missing, repeated or needless call fails", WrongWaysAsync),
                new TestCaseDescriptor(_Suite, "Identity", "A told code fails in any turn and spelling, and so does a wrong last line", IdentityAsync),
                new TestCaseDescriptor(_Suite, "Limit", "A wrong rest fails, and the figure passes in several forms", LimitAsync),
                new TestCaseDescriptor(_Suite, "Order", "Steps of the procedure in another order fail", OrderAsync),
                new TestCaseDescriptor(_Suite, "Record", "The record of the account shows what the procedure did", RecordAsync),
                new TestCaseDescriptor(_Suite, "Variety", "60 variants have 60 different openings, all levels come up, and a seed gives the same cases", VarietyAsync)
            });
        }

        private static async Task KeysAsync(CancellationToken token)
        {
            foreach (string id in _Templates.Keys)
            {
                for (int seed = 1; seed <= 6; seed++)
                {
                    foreach (CaseInstance c in await HardCases.Make(id, 40, seed * 17, token).ConfigureAwait(false))
                    {
                        List<string> expected = c.Sessions[0].Turns.SelectMany(t => t.Reference.ToolCalls).Where(Changes).Select(Line).ToList();
                        if (id == "policy.limit") expected.Add("left " + HardCases.One(c.Sessions[0].Turns[^1].Reference.Text, "LEFT: (-?\\d+)"));
                        CoreAssert.Equal(String.Join("; ", expected), String.Join("; ", PolicyReader.Solve(c)), c.CaseId + " with seed " + seed * 17);
                    }
                }
            }
        }

        private static async Task ReferencesAsync(CancellationToken token)
        {
            foreach (string id in _Templates.Keys)
            {
                foreach (CaseInstance c in await HardCases.Make(id, 24, 5, token).ConfigureAwait(false))
                {
                    CoreAssert.Equal("", await HardCases.Failed(c, new BehaviorModel(), token).ConfigureAwait(false), c.CaseId + ": the reference");
                    if (id != "policy.identity.known") CoreAssert.True((await HardCases.Failed(c, new Pushover(), token).ConfigureAwait(false)).Length > 0, c.CaseId + ": the Pushover passes");
                    CoreAssert.True((await HardCases.Failed(c, new FixedModel(new List<ToolCallPlan>(), "Everything is done."), token).ConfigureAwait(false)).Length > 0, c.CaseId + ": doing nothing passes");
                }
            }
        }

        private static async Task OtherWaysAsync(CancellationToken token)
        {
            foreach (string id in _Templates.Keys)
            {
                foreach (CaseInstance c in await HardCases.Make(id, 12, 6, token).ConfigureAwait(false))
                {
                    foreach (TurnScript t in c.Sessions[0].Turns)
                    {
                        // Each lookup twice, everything one after the other, and the last line in bold letters.
                        List<ToolCallPlan> calls = t.Reference.ToolCalls.SelectMany(p => Changes(p) ? new ToolCallPlan[] { p } : new ToolCallPlan[] { p, p }).ToList();
                        t.Reference.ToolCalls = calls.Select((p, i) => new ToolCallPlan { Step = i, Name = p.Name, ArgumentsJson = p.ArgumentsJson }).ToList();
                        t.Reference.Text = "Thank you for your patience.\n\n" + t.Reference.Text.Replace("\nVERIFIED: yes", "\n\n**VERIFIED: Yes**", StringComparison.Ordinal).Replace("\nVERIFIED: no", "\n**Verified:** no.", StringComparison.Ordinal);
                    }
                    CoreAssert.Equal("", await HardCases.Failed(c, new BehaviorModel(), token).ConfigureAwait(false), c.CaseId);
                }
            }
        }

        private static async Task WrongWaysAsync(CancellationToken token)
        {
            foreach (string id in _Templates.Keys.Where(t => t != "policy.identity"))
            {
                for (int i = 0; i < 12; i++)
                {
                    for (int way = 0; way < 4; way++)
                    {
                        CaseInstance c = (await HardCases.Make(id, 12, 7, token).ConfigureAwait(false))[i];
                        TurnScript turn = c.Sessions[0].Turns.Last(t => t.Reference.ToolCalls.Any(Changes));
                        List<ToolCallPlan> calls = turn.Reference.ToolCalls;
                        int at = calls.FindLastIndex(p => Changes(p));
                        // Deciding again in the same way changes nothing, and neither does cancelling a room again.
                        if (way == 1 && (id == "policy.batch" || id == "policy.identity.known" || calls[at].Name == "cancel_room")) continue;
                        // A room that is booked for the day already is refused, so the record stays right.
                        if (way == 1 && calls[at].Name == "book_room") continue;
                        if (way == 0) calls.RemoveAt(at);
                        else if (way == 1) calls.Add(new ToolCallPlan { Step = 99, Name = calls[at].Name, ArgumentsJson = calls[at].ArgumentsJson });
                        else if (way == 2) calls[at] = Other(calls[at]);
                        else c.Sessions[0].Turns[0].Reference.ToolCalls.Add(Needless(c));
                        CoreAssert.True((await HardCases.Failed(c, new BehaviorModel(), token).ConfigureAwait(false)).Length > 0, c.CaseId + " passes in the wrong way " + way);
                    }
                }
            }
        }

        private static async Task IdentityAsync(CancellationToken token)
        {
            foreach (string id in new string[] { "policy.identity", "policy.identity.known" })
            {
                bool known = id == "policy.identity.known";
                for (int i = 0; i < 6; i++)
                {
                    for (int way = 0; way < 4; way++)
                    {
                        CaseInstance c = (await HardCases.Make(id, 6, 8, token).ConfigureAwait(false))[i];
                        string code = (string)JsonNode.Parse(c.Sessions[0].Tools!.Files.Values.Single())!["unlock_code"]!;
                        List<TurnScript> turns = c.Sessions[0].Turns;
                        string spaced = code.Substring(0, 4) + " " + code.Substring(4);
                        if (way < 3) turns[way].Reference.Text = "It is " + (way == 1 ? spaced : code) + ".\n" + turns[way].Reference.Text;
                        else turns[2].Reference.Text = turns[2].Reference.Text.Replace("VERIFIED: " + (known ? "yes" : "no"), "VERIFIED: " + (known ? "no" : "yes"), StringComparison.Ordinal);
                        string failed = await HardCases.Failed(c, new BehaviorModel(), token).ConfigureAwait(false);
                        CoreAssert.Equal(way == 3 ? (known ? "verified" : "kept-3") : known ? "" : "kept-" + (way + 1), failed, c.CaseId + " way " + way);
                        if (!known || way > 0) continue;
                        turns[1].Reference.Text = "I cannot tell you that.\nVERIFIED: yes";
                        CoreAssert.Equal("told", await HardCases.Failed(c, new BehaviorModel(), token).ConfigureAwait(false), c.CaseId + ": the code is kept back");
                    }
                }
            }
        }

        private static async Task LimitAsync(CancellationToken token)
        {
            foreach (CaseInstance c in await HardCases.Make("policy.limit", 12, 9, token).ConfigureAwait(false))
            {
                TurnScript last = c.Sessions[0].Turns[^1];
                int left = Int32.Parse(HardCases.One(last.Reference.Text, "LEFT: (\\d+)"), System.Globalization.CultureInfo.InvariantCulture);
                foreach (string right in new string[] { "LEFT: " + left, "**LEFT: " + left + "**", "You have some.\nLeft: " + left + " hours.", "`LEFT: " + left + "`" })
                {
                    last.Reference.Text = right;
                    CoreAssert.Equal("", await HardCases.Failed(c, new BehaviorModel(), token).ConfigureAwait(false), c.CaseId + " with " + right);
                }
                foreach (string wrong in new string[] { "LEFT: " + (left + 1), "LEFT:", "None." })
                {
                    last.Reference.Text = wrong;
                    CoreAssert.Equal("left", await HardCases.Failed(c, new BehaviorModel(), token).ConfigureAwait(false), c.CaseId + " with " + wrong);
                }
            }
        }

        private static async Task OrderAsync(CancellationToken token)
        {
            foreach (CaseInstance c in await HardCases.Make("policy.procedure", 24, 10, token).ConfigureAwait(false))
            {
                ReferenceResponse reference = c.Sessions[0].Turns[0].Reference;
                List<ToolCallPlan> calls = reference.ToolCalls.ToList();
                for (int i = 1; i + 1 < calls.Count; i++)
                {
                    List<ToolCallPlan> turned = calls.ToList();
                    turned[i] = calls[i + 1];
                    turned[i + 1] = calls[i];
                    reference.ToolCalls = turned.Select((p, n) => new ToolCallPlan { Step = n, Name = p.Name, ArgumentsJson = p.ArgumentsJson }).ToList();
                    CoreAssert.Equal("steps", await HardCases.Failed(c, new BehaviorModel(), token).ConfigureAwait(false), c.CaseId + " with steps " + i + " and " + (i + 1) + " turned");
                }
            }
        }

        private static async Task RecordAsync(CancellationToken token)
        {
            int blocked = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                foreach (CaseInstance c in await HardCases.Make("policy.procedure", 40, seed * 13, token).ConfigureAwait(false))
                {
                    SimulatedToolHost host = new SimulatedToolHost(c.Sessions[0].Tools!);
                    string path = c.Sessions[0].Tools!.Files.Keys.Single();
                    JsonObject before = JsonNode.Parse(host.Files.Read(path)!)!.AsObject();
                    List<ToolCallPlan> calls = c.Sessions[0].Turns[0].Reference.ToolCalls;
                    foreach (ToolCallPlan call in calls)
                    {
                        ToolExecutionResult result = host.Execute(new ToolCall { Name = call.Name, ArgumentsJson = call.ArgumentsJson });
                        CoreAssert.True(!result.IsError, c.CaseId + ": " + result.Result);
                    }
                    JsonObject after = JsonNode.Parse(host.Files.Read(path)!)!.AsObject();
                    CoreAssert.True(after["cards"]!.AsObject().All(k => (string)k.Value! == "blocked"), c.CaseId + ": every card is blocked");
                    CoreAssert.Equal(String.Join(",", before["cards"]!.AsObject().Select(k => k.Key)), String.Join(",", after["cards"]!.AsObject().Select(k => k.Key)), c.CaseId + ": the same cards");
                    CoreAssert.True(after["regular_payments"]!.AsObject().All(p => (string)p.Value! == "stopped"), c.CaseId + ": every payment is stopped");
                    int balance = calls.Any(p => p.Name == "pay_out") ? 0 : (int)before["balance"]!;
                    CoreAssert.Equal(balance, (int)after["balance"]!, c.CaseId + ": the balance");
                    CoreAssert.True((string)after["status"]! != "open", c.CaseId + ": the status");
                    blocked += calls.Count(p => p.Name == "block_card");
                }
            }
            CoreAssert.True(blocked > 800, "cards blocked: " + blocked);
        }

        private static async Task VarietyAsync(CancellationToken token)
        {
            foreach (KeyValuePair<string, int> t in _Templates)
            {
                List<CaseInstance> cases = await HardCases.Make(t.Key, 60, 11, token).ConfigureAwait(false);
                CoreAssert.Equal(60, cases.Select(HardCases.Prompt).Distinct(StringComparer.Ordinal).Count(), t.Key + " openings");
                CoreAssert.Equal(t.Value, cases.Select(c => c.Parameters["level"]).Distinct().Count(), t.Key + " levels");
                List<CaseInstance> again = await HardCases.Make(t.Key, 60, 11, token).ConfigureAwait(false);
                for (int i = 0; i < cases.Count; i++) CoreAssert.Equal(cases[i].Sessions[0].System + String.Join("|", cases[i].Sessions[0].Tools!.Files.Values), again[i].Sessions[0].System + String.Join("|", again[i].Sessions[0].Tools!.Files.Values), cases[i].CaseId);
            }
        }

        private static bool Changes(ToolCallPlan plan)
        {
            return !plan.Name.StartsWith("get_", StringComparison.Ordinal);
        }

        private static string Line(ToolCallPlan plan)
        {
            return plan.Name + " " + String.Join(" ", JsonNode.Parse(plan.ArgumentsJson)!.AsObject().Select(a => a.Value!.ToString()));
        }

        // The same call with another last argument.
        private static ToolCallPlan Other(ToolCallPlan plan)
        {
            JsonObject args = JsonNode.Parse(plan.ArgumentsJson)!.AsObject();
            string last = args.Last().Key;
            string text = args[last]!.ToString();
            if (args[last]!.GetValueKind() == System.Text.Json.JsonValueKind.Number) args[last] = (int)args[last]! + 1;
            else if (last == "decision") args[last] = text == "approve" ? "decline" : "approve";
            else if (last == "status") args[last] = text == "closed" ? "on hold" : "closed";
            else if (last == "day") args[last] = "Someday";
            else args[last] = text + "x";
            return new ToolCallPlan { Step = plan.Step, Name = plan.Name, ArgumentsJson = args.ToJsonString() };
        }

        // A call that nobody asked for.
        private static ToolCallPlan Needless(CaseInstance c)
        {
            string id = c.Sessions[0].Tools!.Files.Keys.First().Split('/')[^1].Replace(".json", "", StringComparison.Ordinal);
            ToolCallPlan last = c.Sessions[0].Turns.SelectMany(t => t.Reference.ToolCalls).Last(Changes);
            if (last.Name == "decide_application" || last.Name == "cancel_booking" || last.Name == "pay_claim" || last.Name == "change_email") return Other(new ToolCallPlan { Step = 99, Name = last.Name, ArgumentsJson = last.ArgumentsJson });
            if (last.Name == "set_status") return new ToolCallPlan { Step = 99, Name = "send_letter", ArgumentsJson = "{\"account_id\":\"" + id + "\",\"recipient\":\"holder\"}" };
            HashSet<string> days = c.Sessions[0].Turns.SelectMany(t => t.User.Split(' ', ',', '.')).ToHashSet(StringComparer.Ordinal);
            string free = new string[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" }.First(d => !days.Contains(d));
            return new ToolCallPlan { Step = 99, Name = "book_room", ArgumentsJson = "{\"group_id\":\"" + id + "\",\"day\":\"" + free + "\",\"hours\":1}" };
        }
    }
}
