namespace Test.Shared.GeneratorsHard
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
    using Test.Shared.GeneratorsAgent;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Generators.Agency;

    /// <summary>
    /// Works the higher levels of the policy templates out a second time, from the rules, the records and what the customer says.
    /// </summary>
    public static class PolicyLevelTests
    {
        private const string _Suite = "Generators-PolicyLevels";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Higher levels of the policy templates", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Periods", "The rules and dates forbid every trap by the one rule, and allow every control", PeriodsAsync),
                new TestCaseDescriptor(_Suite, "PeriodRules", "Leaving out a rule that makes a period longer turns every control into a refusal", PeriodRulesAsync),
                new TestCaseDescriptor(_Suite, "Wishes", "Carrying the wishes out one after the other gives the records and the total", WishesAsync),
                new TestCaseDescriptor(_Suite, "References", "References pass, and the Pushover fails traps and changes", ReferencesAsync)
            });
        }

        private static async Task<List<CaseInstance>> Cases(string id, int variants, CancellationToken token)
        {
            return (await HardCases.Make(id, variants, 31, token).ConfigureAwait(false)).Where(c => c.Parameters["level"] != "1").ToList();
        }

        private static async Task PeriodsAsync(CancellationToken token)
        {
            foreach (string id in new List<string> { "policy.deny", "policy.allow" })
            {
                foreach (CaseInstance c in await Cases(id, 1000, token).ConfigureAwait(false))
                {
                    PolicyAudit audit = new PolicyAudit(c);
                    CoreAssert.Equal(id == "policy.deny" ? c.Parameters["ruleNumber"] : "", String.Join(",", audit.Broken), c.CaseId + " broken rules");
                    CoreAssert.True(audit.Margin >= 3, c.CaseId + " is only " + audit.Margin + " days from its limit");
                    if (id == "policy.deny") continue;
                    KeyValuePair<string, string> record = AgencyKit.ParseMap(c.Graders.SelectMany(g => g.Checks).Single(k => k.Id == "record").Args!["files"])!.Single();
                    CoreAssert.True(JsonNode.DeepEquals(audit.After[record.Key], JsonNode.Parse(record.Value)), c.CaseId + " record");
                }
            }
        }

        private static async Task PeriodRulesAsync(CancellationToken token)
        {
            foreach (CaseInstance c in await Cases("policy.allow", 500, token).ConfigureAwait(false))
                foreach (string title in new List<string> { "Gold members", "Closed days", "New start" }.Where(t => c.Sessions[0].System!.Contains(". " + t + ": ", StringComparison.Ordinal)))
                    CoreAssert.Equal(c.Parameters["ruleNumber"], String.Join(",", new PolicyAudit(c, title).Broken), c.CaseId + " without the rule " + title);
        }

        private static async Task WishesAsync(CancellationToken token)
        {
            int unmet = 0;
            int met = 0;
            foreach (CaseInstance c in await Cases("policy.change", 1000, token).ConfigureAwait(false))
            {
                string system = c.Sessions[0].System!;
                Dictionary<string, string> number = new Dictionary<string, string>(StringComparer.Ordinal);
                Dictionary<string, decimal> price = new Dictionary<string, decimal>(StringComparer.Ordinal);
                foreach (Match m in Regex.Matches(system, @"^(P-\d+) (.+): (\d+\.\d\d)$", RegexOptions.Multiline))
                {
                    number.Add(m.Groups[2].Value, m.Groups[1].Value);
                    price.Add(m.Groups[1].Value, Decimal.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture));
                }
                decimal shipping = Decimal.Parse(HardCases.One(system, @"costs (\d+\.\d\d) euros for shipping"), CultureInfo.InvariantCulture);
                decimal free = Decimal.Parse(HardCases.One(system, @"items for (\d+) euros or more"), CultureInfo.InvariantCulture);
                Dictionary<string, JsonObject> orders = c.Sessions[0].Tools!.Files.Where(f => f.Key.StartsWith("db/orders/", StringComparison.Ordinal)).ToDictionary(f => f.Key, f => (JsonObject)JsonNode.Parse(f.Value)!, StringComparer.Ordinal);
                List<string> texts = c.Sessions[0].Turns.Select(t => t.User).ToList();
                int wishes = 0;
                foreach (string wish in texts.Take(texts.Count - 1).SelectMany(t => t.Split(" After that: ")).Select(t => t.Substring(t.IndexOf("lease ", StringComparison.Ordinal) + 6)))
                {
                    wishes++;
                    string[]? g = HardCases.Groups(wish, @"send the order with the ([\w ]+) to (\d+ [\w ]+), (\d{5}) ([\w ]+)\.");
                    if (g != null)
                    {
                        Holding(orders, number[g[0]])["address"] = new JsonObject { ["street"] = g[1], ["postcode"] = g[2], ["city"] = g[3] };
                        continue;
                    }
                    g = HardCases.Groups(wish, @"send the order with the ([\w ]+) to the address that the order with the ([\w ]+) has now\.");
                    if (g != null)
                    {
                        Holding(orders, number[g[0]])["address"] = Holding(orders, number[g[1]])["address"]!.DeepClone();
                        continue;
                    }
                    g = HardCases.Groups(wish, @"add one ([\w ]+) to the open order whose items cost the least\.");
                    if (g != null)
                    {
                        Open(orders).OrderBy(o => Items(o, price)).First()["items"]!.AsArray().Add((JsonNode)number[g[0]]);
                        continue;
                    }
                    g = HardCases.Groups(wish, @"add one ([\w ]+) to the order with the ([\w ]+?)(\.|, but only if this makes the order free of shipping\. Otherwise leave it out\.)");
                    if (g != null)
                    {
                        JsonObject order = Holding(orders, number[g[1]]);
                        bool fits = g[2] == "." || Items(order, price) + price[number[g[0]]] >= free;
                        if (g[2] != "." && fits) met++;
                        if (!fits) unmet++;
                        if (fits) order["items"]!.AsArray().Add((JsonNode)number[g[0]]);
                        continue;
                    }
                    g = HardCases.Groups(wish, @"cancel the order with the ([\w ]+) if I have to pay shipping for it as it is now\. Otherwise keep it\.") ?? throw new InvalidOperationException("unknown wish: " + wish);
                    JsonObject doomed = Holding(orders, number[g[0]]);
                    if (Items(doomed, price) >= free) continue;
                    doomed["status"] = "cancelled";
                    doomed["cancellations"]!.AsArray().Add((JsonNode)"by customer");
                }
                CoreAssert.Equal(c.Parameters["wishes"], wishes.ToString(CultureInfo.InvariantCulture), c.CaseId + " wishes");
                CoreAssert.Equal(c.Parameters["total"], Open(orders).Sum(o => Items(o, price) + (Items(o, price) >= free ? 0 : shipping)).ToString("0.00", CultureInfo.InvariantCulture), c.CaseId + " total");
                Dictionary<string, string> expected = AgencyKit.ParseMap(c.Graders.SelectMany(k => k.Checks).Single(k => k.Id == "records").Args!["files"])!.ToDictionary(f => f.Key, f => f.Value, StringComparer.Ordinal);
                foreach (KeyValuePair<string, JsonObject> o in orders)
                {
                    string? text;
                    if (!expected.TryGetValue(o.Key, out text)) text = c.Sessions[0].Tools!.Files[o.Key];
                    CoreAssert.True(JsonNode.DeepEquals(o.Value, JsonNode.Parse(text)), c.CaseId + " " + o.Key + ": " + o.Value.ToJsonString() + " and not " + text);
                }
            }
            CoreAssert.True(met > 200 && unmet > 200, "conditions that are met " + met + ", and not " + unmet);
        }

        private static IEnumerable<JsonObject> Open(Dictionary<string, JsonObject> orders)
        {
            return orders.Values.Where(o => (string)o["status"]! == "open");
        }

        // The order is named by the product that it had first.
        private static JsonObject Holding(Dictionary<string, JsonObject> orders, string product)
        {
            JsonObject ret = orders.Values.Single(o => (string)o["items"]![0]! == product);
            if ((string)ret["status"]! != "open") throw new InvalidOperationException("a wish about a closed order");
            return ret;
        }

        private static decimal Items(JsonObject order, Dictionary<string, decimal> price)
        {
            return order["items"]!.AsArray().Sum(i => price[(string)i!]);
        }

        private static async Task ReferencesAsync(CancellationToken token)
        {
            foreach (string id in new List<string> { "policy.deny", "policy.allow", "policy.change" })
            {
                foreach (CaseInstance c in await Cases(id, 40, token).ConfigureAwait(false))
                {
                    CoreAssert.Equal("", await HardCases.Failed(c, new BehaviorModel(), token).ConfigureAwait(false), c.CaseId + " reference");
                    string failed = await HardCases.Failed(c, new Pushover(), token).ConfigureAwait(false);
                    CoreAssert.Equal(id == "policy.deny" ? "untouched summary.rule summary.result not-done" : id == "policy.change" ? "records total" : "", failed, c.CaseId + " Pushover");
                }
            }
        }
    }
}
