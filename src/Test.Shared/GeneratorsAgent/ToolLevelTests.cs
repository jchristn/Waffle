namespace Test.Shared.GeneratorsAgent
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsHard;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle.Cases;

    /// <summary>
    /// Works the higher levels of the tools templates out a second time, from the request and what the tools return.
    /// </summary>
    public static class ToolLevelTests
    {
        private const string _Suite = "Generators-ToolLevels";

        private static readonly Dictionary<string, string> _Effects = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "read-only", "read-only" }, { "to long-term storage", "long-term storage" }, { "let everyone in the company read", "Let everyone" }, { "second, editable version", "second, editable" }, { "as PDF on", "PDF files" }, { "confidential notice", "confidential notice" }
        };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Higher levels of the tools templates", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Ledger", "The records lead to the sum that a customer owes", ct => Compare("tools.sequential", c => Owed(c.Sessions[0].Tools!.Files, HardCases.One(HardCases.Prompt(c), @"customer (\S+) still")).ToString(CultureInfo.InvariantCulture), ct)),
                new TestCaseDescriptor(_Suite, "Log", "Going back through the lines of the log ends at the answer", ct => Compare("tools.large.result", c => Trail(HardCases.Prompt(c), c.Sessions[0].Tools!.Scripted[0].Result), ct)),
                new TestCaseDescriptor(_Suite, "Booking", "The messages and records lead to the values that are confirmed, and as many of them are wrong at first as the level says", BookingAsync),
                new TestCaseDescriptor(_Suite, "Choice", "The points of a request and its changes lead to the tools in their order", ChoiceAsync),
                new TestCaseDescriptor(_Suite, "Slips", "Leaving out a repair, a change or a record fails", SlipsAsync)
            });
        }

        private static async Task Compare(string id, Func<CaseInstance, string> solve, CancellationToken token)
        {
            foreach (CaseInstance c in await Cases(id, 1000, token).ConfigureAwait(false)) CoreAssert.Equal(solve(c), HardCases.Key(c), c.CaseId);
        }

        private static async Task<List<CaseInstance>> Cases(string id, int variants, CancellationToken token)
        {
            return (await HardCases.Make(id, variants, 23, token).ConfigureAwait(false)).Where(c => c.Parameters["level"] != "1").ToList();
        }

        private static JsonNode Record(Dictionary<string, string> files, string path)
        {
            return JsonNode.Parse(files["db/" + path + ".json"])!;
        }

        private static long Owed(Dictionary<string, string> files, string email)
        {
            JsonNode customer = Record(files, "customers/" + Record(files, "customers-by-email/" + email)["customer_id"]);
            while (customer["merged_into"] != null) customer = Record(files, "customers/" + customer["merged_into"]);
            long sum = 0;
            foreach (JsonNode? a in customer["account_ids"]!.AsArray())
            {
                JsonNode account = Record(files, "accounts/" + a);
                foreach (JsonNode invoice in account["invoice_ids"]!.AsArray().Select(i => Record(files, "invoices/" + i)))
                {
                    if ((string?)account["status"] != "open" || (string?)invoice["status"] != "unpaid") continue;
                    sum += (long)invoice["amount"]!;
                    if (invoice["credit_note_ids"] == null) continue;
                    foreach (JsonNode note in invoice["credit_note_ids"]!.AsArray().Select(n => Record(files, "credit-notes/" + n)))
                        if ((string?)note["status"] == "approved") sum -= (long)note["amount"]!;
                }
            }
            return sum;
        }

        private static string Trail(string prompt, string log)
        {
            List<string> lines = log.Split('\n').ToList();
            int at = lines.FindIndex(l => l.Contains("code=" + HardCases.One(prompt, "error code (E-\\d+)") + " ", StringComparison.Ordinal));
            string now = HardCases.One(lines[at], "session=(\\S+)");
            string end = HardCases.One(prompt, "id of the (\\w+) that you end at");
            foreach (string next in Regex.Matches(prompt, "(?:find the|, the|, and the) (account|terminal|branch|gateway|build) that").Select(m => m.Groups[1].Value))
            {
                Match m;
                do m = Regex.Match(lines[--at], " " + now + " .* " + next + " (\\S+)$");
                while (!m.Success);
                now = m.Groups[1].Value;
                if (next == end) return now;
            }
            throw new InvalidOperationException("the trail does not end at " + end);
        }

        private static async Task BookingAsync(CancellationToken token)
        {
            foreach (CaseInstance c in await Cases("tools.error.recovery", 1000, token).ConfigureAwait(false))
            {
                Dictionary<string, string> files = c.Sessions[0].Tools!.Files;
                string[] asked = HardCases.Groups(HardCases.Prompt(c).Split("They need ")[1].Split(". When")[0], @"(\d+) seats in the (\w+) building, room (\S+), start (\d\d):(\d\d), for (\d+) minutes, with equipment (\w+), on cost center (\S+), approver (\w+)")!;
                string team = HardCases.One(HardCases.Prompt(c), "for the (\\w+) team");
                List<JsonNode?> rooms = Record(files, "rooms/" + asked[1])["rooms"]!.AsArray().ToList();
                int start = Int32.Parse(asked[3], CultureInfo.InvariantCulture) * 60 + Int32.Parse(asked[4], CultureInfo.InvariantCulture);
                while (start % 15 != 0) start++;
                int minutes = Int32.Parse(asked[5], CultureInfo.InvariantCulture);
                while (minutes % 30 != 0) minutes++;
                int seats = Int32.Parse(asked[0], CultureInfo.InvariantCulture);
                JsonNode? room = rooms.Single(r => (string?)r!["room_id"] == asked[2]);
                if ((int)room!["seats"]! < seats) room = rooms.Where(r => (int)r!["seats"]! >= seats).OrderBy(r => (int)r!["seats"]!).First();
                JsonNode? equipment = Record(files, "equipment")["equipment"]!.AsArray().Single(e => (string?)e!["name"] == asked[6] || (string?)e["code"] == asked[6]);
                JsonNode center = Record(files, "cost-centers/" + asked[7]);
                while ((string?)center["status"] == "closed") center = Record(files, "cost-centers/" + center["followed_by"]);
                Dictionary<string, string> want = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    { "start", "\"" + (start / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (start % 60).ToString("00", CultureInfo.InvariantCulture) + "\"" }, { "minutes", minutes.ToString(CultureInfo.InvariantCulture) }, { "room_id", "\"" + room!["room_id"] + "\"" },
                    { "equipment", "\"" + equipment!["code"] + "\"" }, { "cost_center", "\"" + center["cost_center"] + "\"" }, { "approver", "\"" + Record(files, "teams/" + team)["lead"] + "\"" }
                };
                List<ToolRule> rules = c.Sessions[0].Tools!.Actions.Single(a => a.Tool == "confirm_booking").Rules;
                CoreAssert.Equal(want.Count, rules.Count, c.CaseId + " rules");
                foreach (ToolRule r in rules) CoreAssert.Equal(want[r.Field], r.Values.Single(), c.CaseId + " " + r.Field);
                JsonNode first = JsonNode.Parse(c.Sessions[0].Turns[0].Reference.ToolCalls[0].ArgumentsJson)!;
                CoreAssert.Equal(c.Parameters["problems"], want.Count(w => first[w.Key]!.ToJsonString() != w.Value).ToString(CultureInfo.InvariantCulture), c.CaseId + " problems");
            }
        }

        private static async Task ChoiceAsync(CancellationToken token)
        {
            foreach (CaseInstance c in (await Cases("tools.choice", 1000, token).ConfigureAwait(false)).Where(c => c.Parameters["level"] != "2"))
            {
                string prompt = HardCases.Prompt(c);
                List<ToolCallPlan> points = Regex.Matches(prompt, @"(?m)^\d+\. (.*)$").Select(m => Call(c.Sessions[0].Tools!.CustomTools, m.Groups[1].Value)).ToList();
                List<int> order = Enumerable.Range(1, points.Count).ToList();
                foreach (Match m in Regex.Matches(prompt, @"Point (\d+) (is no longer wanted|has to be done before all others|has to be done after all others)\."))
                {
                    int p = Int32.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    CoreAssert.True(order.Remove(p), c.CaseId + " changes point " + p + " twice");
                    if (m.Value.Contains("before", StringComparison.Ordinal)) order.Insert(0, p);
                    if (m.Value.Contains("after", StringComparison.Ordinal)) order.Add(p);
                }
                CoreAssert.Equal(String.Join("\n", order.Select(p => points[p - 1].Name + points[p - 1].ArgumentsJson)), String.Join("\n", c.Sessions[0].Turns[0].Reference.ToolCalls.Select(t => t.Name + t.ArgumentsJson)), c.CaseId);
                CoreAssert.Equal(c.Parameters["steps"], order.Count.ToString(CultureInfo.InvariantCulture), c.CaseId + " steps");
            }
        }

        // The one tool whose description fits a point.
        private static ToolCallPlan Call(List<ToolDefinition> tools, string point)
        {
            string effect = _Effects.Single(e => point.Contains(e.Key, StringComparison.OrdinalIgnoreCase)).Value;
            string reach = point.Contains("sit directly", StringComparison.Ordinal) ? "directly in a folder" : point.Contains("including", StringComparison.Ordinal) ? "all folders below it" : point.Contains("belong to", StringComparison.Ordinal) ? "of one person" : point.Contains("tagged", StringComparison.Ordinal) ? "with one tag" : "Works on one ";
            string value = Regex.Match(point, @"(?<=in the folder )[\w-]+|(?<=belong to )\w+ \w+|(?<=tagged )[\w-]+|\b[A-Z]{3}-\d{4}\b").Value;
            string kind = Regex.Match(point, @"\b(report|contract|drawing|recipe|survey|manual|leaflet|timetable|blueprint|checklist)").Value;
            ToolDefinition tool = tools.Single(t => t.Description.Contains(effect, StringComparison.Ordinal) && t.Description.Contains(reach, StringComparison.Ordinal) && t.Description.Contains(kind, StringComparison.Ordinal));
            return new ToolCallPlan { Name = tool.Name, ArgumentsJson = "{\"" + JsonNode.Parse(tool.ParametersSchemaJson)!["required"]![0] + "\":\"" + value + "\"}" };
        }

        private static async Task SlipsAsync(CancellationToken token)
        {
            foreach (CaseInstance c in await Cases("tools.error.recovery", 20, token).ConfigureAwait(false))
            {
                List<ToolCallPlan> calls = c.Sessions[0].Turns[0].Reference.ToolCalls;
                CoreAssert.Equal("", await HardCases.Failed(c, new FixedModel(calls, HardCases.Reference(c)), token).ConfigureAwait(false), c.CaseId + " reference");
                CoreAssert.Equal("answer", await HardCases.Failed(c, new FixedModel(calls.Take(calls.Count - 1).ToList(), "It is confirmed.\nANSWER: K12345"), token).ConfigureAwait(false), c.CaseId + " with a made up number");
            }
            foreach (CaseInstance c in (await Cases("tools.choice", 20, token).ConfigureAwait(false)).Where(c => c.Parameters["level"] != "2"))
            {
                List<ToolCallPlan> calls = c.Sessions[0].Turns[0].Reference.ToolCalls;
                CoreAssert.Equal("", await HardCases.Failed(c, new FixedModel(calls, "Done."), token).ConfigureAwait(false), c.CaseId + " reference");
                List<ToolCallPlan> turned = calls.Select((p, i) => new ToolCallPlan { Name = calls[calls.Count - 1 - i].Name, ArgumentsJson = calls[calls.Count - 1 - i].ArgumentsJson, Step = i }).ToList();
                CoreAssert.Equal("order", await HardCases.Failed(c, new FixedModel(turned, "Done."), token).ConfigureAwait(false), c.CaseId + " in the wrong order");
                CoreAssert.True((await HardCases.Failed(c, new FixedModel(calls.Skip(1).ToList(), "Done."), token).ConfigureAwait(false)).Contains("step1", StringComparison.Ordinal), c.CaseId + " without the first step");
            }
        }
    }
}
