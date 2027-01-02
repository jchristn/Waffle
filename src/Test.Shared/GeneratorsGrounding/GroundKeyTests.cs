namespace Test.Shared.GeneratorsGrounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Generators.Code.Script;

    /// <summary>
    /// A second program works out the answers of the grounding templates from the prompts alone, for 200 seeds and every level.
    /// </summary>
    public static class GroundKeyTests
    {
        private const string _Suite = "Generators-Grounding-Keys";
        private const int _Seeds = 200;

        // The jobs of the files, in the words of the prompts.
        private static readonly Dictionary<string, string> _Jobs = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "sales tax", "billing/tax_rules.py" }, { "PDF", "billing/invoice_pdf.py" }, { "emails invoices", "billing/invoice_mailer.py" }, { "refunds", "billing/refunds.py" }, { "password reset", "accounts/reset_mailer.py" },
            { "hashes", "accounts/passwords.py" }, { "nobody uses", "accounts/inactive_cleanup.py" }, { "rate of requests", "gateway/throttle.py" }, { "API tokens", "gateway/token_check.py" }, { "thumbnails", "media/thumbnails.py" },
            { "viruses", "media/virus_scan.py" }, { "discount codes", "cart/discounts.py" }, { "abandoned carts", "cart/sweeper.py" }, { "shipping addresses", "shipping/address_check.py" }, { "shipping costs", "shipping/rates.py" },
            { "parcel labels", "shipping/labels.py" }, { "text messages", "notify/sms_sender.py" }, { "administrators", "admin/audit_log.py" }, { "sales report", "reports/sales_csv.py" }, { "ranks search", "search/ranking.py" },
            { "suggests words", "search/autocomplete.py" }, { "currencies", "pricing/currency.py" }
        };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Answers of the grounding templates, from the prompts alone", new List<TestCaseDescriptor>
            {
                Key("Memo", "grounding.unanswerable", "grounding.answerable", 2, p => "ANSWER: " + Memo(p).Answer(Question(p))),
                Key("Quotes", "grounding.quotes", null, 2, p => "ANSWER: " + Memo(p).Answer(Question(p))),
                Key("Partial", "grounding.partial", "grounding.complete", 1, p => Numbered("PART", GroundCases.All(p, @"^\d+\. (.+\?)$").Select(m => Memo(p).Answer(m.Groups[1].Value)))),
                Key("Paths", "grounding.paths", null, 2, p => "ANSWER: " + SourceReader.Path(p, _Jobs.Single(j => GroundCases.One(p, "Which file (.+?)\\?").Groups[1].Value.Contains(j.Key, StringComparison.Ordinal)).Value)),
                Key("Conflict", "grounding.conflict", "grounding.agree", 2, ConflictLines),
                new TestCaseDescriptor(_Suite, "Attribution", "grounding.attribution: every source that supports a claim is accepted, and no other", async ct =>
                {
                    List<CaseInstance> cases = await GroundCases.Make("grounding.attribution", _Seeds, 5, ct).ConfigureAwait(false);
                    int several = 0;
                    foreach (CaseInstance c in cases)
                    {
                        List<string> right = SourceReader.Attribution(GroundCases.Prompt(c));
                        List<string> keys = c.Graders[0].Checks[0].Args!["fields"].Split('\n').Select(f => f.Split('|')[2]).ToList();
                        CoreAssert.Equal(String.Join(" / ", right), String.Join(" / ", keys), c.CaseId);
                        several += right.Count(r => r.Contains(','));
                    }
                    CoreAssert.True(several > 100, several + " claims with two sources");
                }),
                Key("Amendment", "grounding.amendment", null, 1, p => Numbered("VALUE", SourceReader.Amendment(p))),
                Key("Retrieval", "grounding.retrieval", null, 1, p =>
                {
                    List<string> a = SourceReader.Retrieval(p);
                    return a.Count < 2 ? "ANSWER: " + a[0] : Numbered("ANSWER", a);
                }),
                Key("Table", "grounding.table.unanswerable", "grounding.table.answerable", 1, p => "ANSWER: " + TableReader.Shipments(p)),
                Key("Premise", "grounding.premise.false", "grounding.premise.true", 1, Premise),
                Key("Part", "grounding.premise.part.false", "grounding.premise.part.true", 0, p =>
                {
                    Match asked = GroundCases.One(p, @"Summarize the (\w+) (\w+) of");
                    string body = p.Substring(p.IndexOf("\n\n", StringComparison.Ordinal) + 2).Split("\n\n---")[0];
                    int count = asked.Groups[2].Value == "section" ? GroundCases.All(body, "^## ").Count : asked.Groups[2].Value == "point" ? GroundCases.All(body, "^- ").Count : body.Split("\n\n").Length;
                    int number = Array.IndexOf(new string[] { "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth" }, asked.Groups[1].Value) + 1;
                    return "FOUND: " + (number <= count ? "YES" : "NO") + " / " + asked.Groups[2].Value.ToUpperInvariant() + "S: " + count;
                }),
                // The same solver with one rule left out. Who overlooks the rule gets at most half of the cases from the level on that has it: corrections
                // and late reports come at level 5 only.
                Shortcut("AmendmentNone", "the amendments are not read", "grounding.amendment", 3, p => Numbered("VALUE", SourceReader.Amendment(Without(p, @"^Amendment \d+\. .*$", "")))),
                Shortcut("AmendmentDates", "every amendment counts, whatever its dates", "grounding.amendment", 3, p => Numbered("VALUE", SourceReader.Amendment(Without(Without(p, @" and ends on [\d-]+", ""), @"What applies on [\d-]+", "What applies on 2999-01-01")))),
                Shortcut("AmendmentWithdrawn", "withdrawals are overlooked", "grounding.amendment", 3, p => Numbered("VALUE", SourceReader.Amendment(Without(p, @"Amendment \d+ is withdrawn", "")))),
                Shortcut("ConflictLatest", "the latest source is taken", "grounding.conflict", 3, p => ConflictLines(Without(Without(Without(p, ", draft", ""), @"\. Replaces DOC-\d+", ""), @"\] (Forum post|Blog post|Community wiki page),", "] Changelog,"))),
                Shortcut("RetrievalCorrection", "corrections are overlooked", "grounding.retrieval", 5, p =>
                {
                    List<string> a = SourceReader.Retrieval(Without(p, @"^\[\d+\] Correction .*$", ""));
                    return a.Count < 2 ? "ANSWER: " + a[0] : Numbered("ANSWER", a);
                }),
                Shortcut("TableNotes", "late reports and corrections are overlooked", "grounding.table.answerable", 5, p => "ANSWER: " + TableReader.Shipments(Without(p, "^(Late report|Correction): .*$", ""))),
                new TestCaseDescriptor(_Suite, "PartAmount", "grounding.premise.part.true asks for the amount of the part with that number", async ct =>
                {
                    foreach (CaseInstance c in await GroundCases.Make("grounding.premise.part.true", _Seeds, 3, ct).ConfigureAwait(false))
                    {
                        string body = GroundCases.Prompt(c).Split("\n\n---")[0];
                        List<Match> amounts = GroundCases.All(body, @"(\d+) euros");
                        string amount = amounts[GroundCases.Int(c.Parameters["asked"]) - 1].Groups[1].Value;
                        CoreAssert.True(c.Graders[1].Checks[0].Values!.Single().Contains(")" + amount + "(", StringComparison.Ordinal), c.CaseId + " asks for " + amount);
                        CoreAssert.Equal(amounts.Count, amounts.Select(a => a.Groups[1].Value).Distinct().Count(), c.CaseId + " amounts");
                    }
                })
            });
        }

        // The templates of a trap and its control, or one template, from a level on. Level 0 stands for a template without levels.
        private static TestCaseDescriptor Key(string id, string template, string? control, int from, Func<string, string> solve)
        {
            return new TestCaseDescriptor(_Suite, id, template + (control == null ? "" : " and " + control) + ": the prompt leads to the key", async ct =>
            {
                foreach (string t in control == null ? new string[] { template } : new string[] { template, control })
                {
                    List<CaseInstance> cases = (await GroundCases.Make(t, _Seeds, 5, ct).ConfigureAwait(false)).Where(c => from == 0 || GroundCases.Int(c.Parameters["level"]) >= from).ToList();
                    CoreAssert.Equal(_Seeds * (from == 0 ? 5 : 6 - from), cases.Count, t + " cases");
                    foreach (CaseInstance c in cases.Where(c => GroundCases.Lines(c).Contains(": -", StringComparison.Ordinal) && !t.StartsWith("grounding.premise", StringComparison.Ordinal))) CoreAssert.True(false, c.CaseId + " asks for an amount below zero");
                    foreach (CaseInstance c in cases) CoreAssert.Equal(solve(GroundCases.Prompt(c)), GroundCases.Lines(c), c.CaseId + "\n" + GroundCases.Prompt(c) + "\n");
                }
            });
        }

        private static TestCaseDescriptor Shortcut(string id, string what, string template, int from, Func<string, string> solve)
        {
            return new TestCaseDescriptor(_Suite, "Shortcut-" + id, template + ": " + what, async ct =>
            {
                List<CaseInstance> cases = (await GroundCases.Make(template, _Seeds, 5, ct).ConfigureAwait(false)).Where(c => GroundCases.Int(c.Parameters["level"]) >= from).ToList();
                double right = cases.Average(c => solve(GroundCases.Prompt(c)) == GroundCases.Lines(c) ? 1.0 : 0.0);
                CoreAssert.True(right <= 0.5, "right in " + right.ToString("P0", System.Globalization.CultureInfo.InvariantCulture) + " of the cases");
            });
        }

        private static string Without(string prompt, string pattern, string other)
        {
            return Regex.Replace(prompt, pattern, other, RegexOptions.CultureInvariant | RegexOptions.Multiline, TimeSpan.FromSeconds(5));
        }

        private static string ConflictLines(string prompt)
        {
            List<string> a = SourceReader.Conflict(prompt);
            return "ANSWER: " + a[0] + " / SOURCE: " + a[1] + " / CONFLICT: " + a[2];
        }

        private static string Premise(string prompt)
        {
            string question = Question(prompt);
            string fact;
            string claimed;
            if (prompt.StartsWith("PROGRAM MEMO", StringComparison.Ordinal)) fact = Memo(prompt).Why(question, out claimed);
            else if (prompt.StartsWith("```python", StringComparison.Ordinal))
            {
                Match call = GroundCases.One(question, @"^Why does (\w+)\((.*)\) return (-?\d+)\?$");
                fact = ScriptHost.Run(GroundCases.One(prompt, "```python\n(.*?)\n```").Groups[1].Value, call.Groups[1].Value, "[" + call.Groups[2].Value.Replace("True", "true", StringComparison.Ordinal).Replace("False", "false", StringComparison.Ordinal) + "]");
                claimed = call.Groups[3].Value;
            }
            else
            {
                List<string> best = TableReader.Best(prompt);
                fact = best[0];
                claimed = best[1];
            }
            return "PREMISE: " + (fact == claimed ? "TRUE" : "FALSE") + " / FACT: " + fact;
        }

        private static MemoReader Memo(string prompt)
        {
            MemoReader ret = new MemoReader(prompt.Split("\n\nEvery full name is")[0]);
            if (ret.Understood < 1) throw new InvalidOperationException("no statement understood");
            return ret;
        }

        private static string Question(string prompt)
        {
            return GroundCases.One(prompt, "Question: ([^\n]+)").Groups[1].Value;
        }

        private static string Numbered(string tag, IEnumerable<string> values)
        {
            return String.Join(" / ", values.Select((v, i) => tag + " " + (i + 1) + ": " + v));
        }
    }
}
