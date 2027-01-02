namespace Test.Shared.GeneratorsCoding
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsHard;
    using Touchstone.Core;
    using Waffle.Cases;

    /// <summary>
    /// The code.logs.correlate tests, with a second solver that reads only the prompt.
    /// </summary>
    public static class LogsTests
    {
        private const string _Suite = "Generators-Logs";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "code.logs", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Sound", "Distinct cases, levels, references that pass and hints that fail", async ct =>
                {
                    await CodingCases.Sound("code.logs.correlate", 5, "CodeGuesser", ct).ConfigureAwait(false);
                }),
                new TestCaseDescriptor(_Suite, "FromText", "The prompt alone gives the key, and no second way is as long", async ct =>
                {
                    foreach (CaseInstance c in await CodingCases.Many("code.logs.correlate", 60, 20, ct).ConfigureAwait(false))
                    {
                        string prompt = HardCases.Prompt(c);
                        List<JsonNode> lines = Regex.Match(prompt, @"```json\n(.*?)\n```", RegexOptions.Singleline).Groups[1].Value.Split('\n').Select(l => JsonNode.Parse(l)!).ToList();
                        Dictionary<string, double> ahead = new Dictionary<string, double>(StringComparer.Ordinal);
                        foreach (JsonNode l in lines.Where(l => (string)l["event"]! == "clock.check")) ahead[(string)l["service"]!] = (At(l, "time") - At(l, "true_time")).TotalMilliseconds;
                        foreach (Match m in Regex.Matches(prompt, @"(?m)^- (\w+): (\d+) ms (ahead|behind)$")) ahead[m.Groups[1].Value] = Double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) * (m.Groups[3].Value == "ahead" ? 1 : -1);
                        string trace = HardCases.One(prompt, @"Look at trace (\w+)\.");
                        List<KeyValuePair<string, double>> ways = new List<KeyValuePair<string, double>>();
                        foreach (JsonNode got in lines.Where(l => (string?)l["trace"] == trace && (string)l["event"]! == "receive"))
                        {
                            string from = (string)got["from"]!;
                            string to = (string)got["service"]!;
                            JsonNode sent = lines.Single(l => (string?)l["trace"] == trace && (string)l["event"]! == "send" && (string)l["service"]! == from && (string)l["to"]! == to && (int?)l["attempt"] == (int?)got["attempt"]);
                            ways.Add(new KeyValuePair<string, double>(to, (At(got, "time") - At(sent, "time")).TotalMilliseconds - ahead.GetValueOrDefault(to) + ahead.GetValueOrDefault(from)));
                        }
                        List<KeyValuePair<string, double>> order = ways.OrderByDescending(w => w.Value).ToList();
                        CoreAssert.True(order[0].Value > order[1].Value + 7, c.CaseId + " two ways are about as long");
                        CoreAssert.Equal(HardCases.Reference(c).Substring(HardCases.Reference(c).IndexOf('\n', StringComparison.Ordinal) + 1), "SERVICE: " + order[0].Key + "\nANSWER: " + order[0].Value.ToString("0", CultureInfo.InvariantCulture), c.CaseId + "\n" + prompt);
                    }
                }),
                new TestCaseDescriptor(_Suite, "Replies", "The service and the number pass in any usual form", async ct =>
                {
                    CaseInstance c = (await HardCases.Make("code.logs.correlate", 5, 9, ct).ConfigureAwait(false))[0];
                    string service = HardCases.One(HardCases.Reference(c), "(?m)^SERVICE: ([^\n]*)$");
                    string other = HardCases.One(HardCases.Reference(c), @"The way from (\w+) to");
                    string ms = HardCases.Key(c);
                    await CodingCases.Judged(c, ct,
                        "+SERVICE: " + service + "\nANSWER: " + ms,
                        "+After the clocks are corrected, this way is longest.\n\n**SERVICE: " + service + "**\n**ANSWER: " + ms + "**",
                        "+SERVICE: `" + service + "`\nANSWER: " + ms + " ms",
                        "+SERVICE: " + service.ToUpperInvariant() + "\nANSWER: " + ms + " milliseconds",
                        "+**SERVICE:** " + service + "\n\n**ANSWER:** " + ms + ".",
                        "+ANSWER: " + ms + "ms\nSERVICE: " + service,
                        "-SERVICE: " + other + "\nANSWER: " + ms,
                        "-SERVICE: " + service + "\nANSWER: " + ms + "0",
                        "-SERVICE: " + service,
                        "-ANSWER: " + ms,
                        "-SERVICE: " + other + " or " + service + "\nANSWER: " + ms,
                        "-The logs do not show it.").ConfigureAwait(false);
                })
            });
        }

        private static DateTime At(JsonNode line, string field)
        {
            return DateTime.Parse((string)line[field]!, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
        }
    }
}
