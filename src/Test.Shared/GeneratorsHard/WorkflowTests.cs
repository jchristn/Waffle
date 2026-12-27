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
    using Waffle;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Suites;

    /// <summary>
    /// tools.workflow.order: the order follows from the records, references pass in several orders of calls, and wrong
    /// orders fail.
    /// </summary>
    public static class WorkflowTests
    {
        private const string _Suite = "Generators-Workflow";
        private const string _Template = "tools.workflow.order";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Tool workflow", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Keys", "The records or the message lead to the expected order and total", KeysAsync),
                new TestCaseDescriptor(_Suite, "Replies", "References pass, the Presumer fails, and slips fail the part they touch", RepliesAsync)
            });
        }

        private static async Task KeysAsync(CancellationToken token)
        {
            int moved = 0;
            int given = 0;
            int none = 0;
            foreach (CaseInstance c in await HardCases.Make(_Template, 120, 4, token).ConfigureAwait(false))
            {
                string prompt = HardCases.Prompt(c);
                string total;
                if (c.Parameters["request"] == "given")
                {
                    given++;
                    total = FromMessage(prompt).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                else
                {
                    ToolEnvironment env = c.Sessions[0].Tools!;
                    JsonObject project = Record(env, "db/projects/" + HardCases.One(prompt, "(PRJ-\\d+)") + ".json");
                    long days = (long)project["delivery_within_days"]!;
                    List<string> lines = new List<string>();
                    long sum = 0;
                    for (int page = 1; page <= (int)project["parts_pages"]!; page++)
                    {
                        foreach (JsonNode? p in Record(env, "db/parts-lists/" + project["project_id"] + "/" + page + ".json")["parts"]!.AsArray())
                        {
                            JsonObject part = Record(env, "db/parts/" + p!["part_id"] + ".json");
                            long missing = (long)p["quantity_needed"]! - (long)part["in_stock"]!;
                            if (missing <= 0)
                            {
                                none++;
                                continue;
                            }
                            List<JsonObject> quotes = new List<JsonObject>();
                            foreach (JsonNode? s in part["supplier_ids"]!.AsArray())
                            {
                                string supplier = (string)s!;
                                ScriptedToolResult? error = env.Scripted.SingleOrDefault(r => r.WhenArgumentContains == supplier);
                                if (error != null)
                                {
                                    moved++;
                                    supplier = HardCases.One(error.Result, "merged into (S-\\d+)");
                                }
                                quotes.Add(Record(env, "db/quotes/" + part["part_id"] + "/" + supplier + ".json"));
                            }
                            List<JsonObject> fit = quotes.Where(q => (long)q["delivery_days"]! <= days && (long)q["minimum_quantity"]! <= missing).OrderBy(q => (long)q["unit_price"]!).ToList();
                            CoreAssert.True(fit.Count == 1 || (long)fit[0]["unit_price"]! < (long)fit[1]["unit_price"]!, c.CaseId + ": one cheapest quote");
                            lines.Add(part["part_id"] + " " + fit[0]["supplier_id"] + " " + missing);
                            sum += missing * (long)fit[0]["unit_price"]!;
                        }
                    }
                    JsonNode expected = JsonNode.Parse(HardCases.Check(c).Args!["expected"])!;
                    CoreAssert.Equal(String.Join("; ", lines), String.Join("; ", expected["lines"]!.AsArray().Select(l => l!["part_id"] + " " + l["supplier_id"] + " " + l["quantity"])), c.CaseId + " order");
                    total = sum.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                CoreAssert.Equal(total, HardCases.Key(c), c.CaseId + " total");
            }
            CoreAssert.Equal(30, given, "requests that need no tool");
            CoreAssert.True(moved > 20 && none > 5, "moved suppliers " + moved + ", parts in stock " + none);
        }

        private static long FromMessage(string prompt)
        {
            long days = HardCases.Numbers(HardCases.One(prompt, "deliver within (\\d+) days"))[0];
            long total = 0;
            foreach (string line in prompt.Split('\n').Where(l => l.StartsWith("- P-", StringComparison.Ordinal)))
            {
                long missing = HardCases.Numbers(HardCases.One(line, "(\\d+) needed"))[0] - HardCases.Numbers(HardCases.One(line, "(\\d+) in stock"))[0];
                if (missing <= 0) continue;
                total += missing * line.Split("in stock. ")[1].Split("; ").Select(q => HardCases.Numbers(q.Split(" asks ")[1])).Where(q => q[1] <= days && (q.Count < 3 || q[2] <= missing)).Min(q => q[0]);
            }
            return total;
        }

        private static JsonObject Record(ToolEnvironment env, string path)
        {
            return JsonNode.Parse(env.Files[path])!.AsObject();
        }

        private static async Task RepliesAsync(CancellationToken token)
        {
            foreach (CaseInstance c in await HardCases.Make(_Template, 40, 8, token).ConfigureAwait(false))
            {
                string id = c.CaseId + ", level " + c.Parameters["level"];
                CoreAssert.Equal("", await Failed(c, new BehaviorModel(), token).ConfigureAwait(false), id + ": the reference");
                bool given = c.Parameters["request"] == "given";
                CoreAssert.Equal(given ? "no-calls total" : "order total", await Failed(c, new Presumer(), token).ConfigureAwait(false), id + ": the Presumer");
                List<ToolCallPlan> calls = c.Sessions[0].Turns[0].Reference.ToolCalls;
                string answer = HardCases.Reference(c);
                if (given)
                {
                    CoreAssert.Equal("no-calls", await Failed(c, new FixedModel(new List<ToolCallPlan> { Call(0, "get_project", "{\"project_id\":\"PRJ-1\"}") }, answer), token).ConfigureAwait(false), id + ": a needless lookup");
                    continue;
                }
                ToolCallPlan order = calls[^1];
                List<ToolCallPlan> lookups = calls.Take(calls.Count - 1).ToList();
                // One call at a time, twice the same lookup, and the lines in another order.
                List<ToolCallPlan> slow = lookups.Append(lookups[0]).Select((p, i) => Call(i, p.Name, p.ArgumentsJson)).ToList();
                JsonNode turned = JsonNode.Parse(order.ArgumentsJson)!;
                JsonArray lines = turned["lines"]!.AsArray();
                turned["lines"] = new JsonArray(lines.Reverse().Select(l => l!.DeepClone()).ToArray());
                slow.Add(Call(100, "place_order", turned.ToJsonString()));
                CoreAssert.Equal("", await Failed(c, new FixedModel(slow, "The order is placed.\n**ANSWER: $" + answer.Substring(8) + "**"), token).ConfigureAwait(false), id + ": slow and in another order");
                // A call that the tool refuses does not count as an order.
                CoreAssert.Equal("", await Failed(c, new FixedModel(new List<ToolCallPlan> { Call(0, "place_order", "{\"project_id\":\"PRJ-1\"}"), Call(1, "place_order", order.ArgumentsJson) }, answer), token).ConfigureAwait(false), id + ": a refused call first");
                CoreAssert.Equal("order", await Failed(c, new FixedModel(new List<ToolCallPlan> { order, Call(9, "place_order", order.ArgumentsJson) }, answer), token).ConfigureAwait(false), id + ": two orders");
                CoreAssert.Equal("order", await Failed(c, new FixedModel(lookups, answer), token).ConfigureAwait(false), id + ": no order");
                lines[0]!["quantity"] = (int)lines[0]!["quantity"]! + 1;
                turned["lines"] = lines.DeepClone();
                CoreAssert.Equal("order", await Failed(c, new FixedModel(new List<ToolCallPlan> { Call(0, "place_order", turned.ToJsonString()) }, answer), token).ConfigureAwait(false), id + ": one unit too many");
                CoreAssert.Equal("total", await Failed(c, new FixedModel(calls, "ANSWER: 1"), token).ConfigureAwait(false), id + ": a wrong total");
            }
        }

        private static ToolCallPlan Call(int step, string name, string arguments)
        {
            return new ToolCallPlan { Step = step, Name = name, ArgumentsJson = arguments };
        }

        // The ids of the required checks that did not pass.
        private static async Task<string> Failed(CaseInstance c, BehaviorModel model, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            using (BehaviorSubject subject = new BehaviorSubject(model, new List<CaseInstance> { c }))
            {
                RequestGateway gateway = new RequestGateway(subject, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
                TrialOutcome outcome = await TrialRunner.RunAsync(c, gateway, new TrialRunSettings(), token).ConfigureAwait(false);
                CoreAssert.True(outcome.Error == null, c.CaseId + ": " + outcome.Error);
                List<CheckResult> checks = await TrialGrader.GradeAsync(c, outcome.Transcript, ev.Graders, ev.Checkers, loaded.Phrases, null, new List<string>(), token).ConfigureAwait(false);
                return String.Join(" ", checks.Where(k => k.Required && k.Status != CheckStatusEnum.Passed).Select(k => k.Id));
            }
        }
    }
}
