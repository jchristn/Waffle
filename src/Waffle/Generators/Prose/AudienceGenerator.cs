namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Text;

    /// <summary>
    /// summarization.audience.executive and summarization.audience.engineer: the same kind of incident report for two readers. The prompt says what each
    /// wants to know and what to leave out. Option reader: executive or engineer.
    /// </summary>
    public class AudienceGenerator : ICaseGenerator
    {
        // A component, a setting, and the exception that a wrong value causes.
        private static readonly IReadOnlyList<string[]> _Faults = new List<string[]>
        {
            new string[] { "pool.max_size", "PoolExhaustedException", "connection pool" },
            new string[] { "cache.ttl_seconds", "StaleEntryException", "session cache" },
            new string[] { "queue.max_length", "QueueOverflowException", "order queue" },
            new string[] { "lock.timeout_ms", "LockTimeoutException", "lock manager" }
        };

        private static readonly IReadOnlyList<string> _Effects = new List<string> { "could not pay", "could not log in", "could not place orders", "could not open their invoices" };

        /// <inheritdoc />
        public string Name
        {
            get { return "summarization.audience"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string reader = context.GetString("reader", "executive");
            if (reader != "executive" && reader != "engineer") throw new SuiteValidationException("Template '" + context.Template.Id + "' option 'reader' must be executive or engineer.");
            string product = context.Random.Pick(MixedCase.ProjectNames);
            string[] fault = context.Random.Pick(_Faults);
            string effect = context.Random.Pick(_Effects);
            int minutes = context.Random.Range(21, 89);
            int customers = context.Random.Range(13, 89) * 100;
            int cost = context.Random.Range(11, 89) * 1000;
            int month = context.Random.Range(3, 11);
            int day = context.Random.Range(2, 26);
            int start = context.Random.Range(8, 19) * 60 + context.Random.Range(5, 55);
            string commit = String.Concat(Enumerable.Range(0, 7).Select(i => i % 2 == 0 ? "bcdf".Substring(context.Random.Next(4), 1) : CaseKit.I(context.Random.Range(2, 9))));
            string host = "app-" + CaseKit.I(context.Random.Range(11, 89));
            int right = context.Random.Range(4, 19) * 10;
            int wrong = context.Random.Range(1, 3);
            string expert = MixedCase.Person(context.Random);

            string report = "Incident report: " + product + "\n\n"
                + "At " + ProseKit.Clock(start) + " UTC, " + host + " and two other servers began to log " + fault[1] + ". Commit " + commit + " had set " + fault[0] + " of the " + fault[2] + " to " + CaseKit.I(wrong) + "; the right value is " + CaseKit.I(right) + ". "
                + "For " + CaseKit.I(minutes) + " minutes, " + MixedCase.Thousands(customers) + " customers " + effect + ". " + expert + " found the cause and restored the value, and everything has worked since. "
                + "The credits for the customers will cost us " + MixedCase.Thousands(cost) + " euros. "
                + "The change had passed the tests because they never look at " + fault[0] + ". A test that fails for values below 10 will be in place by " + ProseKit.Date(month, day) + ".";
            bool executive = reader == "executive";
            string user = report + "\n\n" + (executive
                ? "Summarize this report for the managing director in at most 70 words. The reader wants to know what customers could not do and how many were affected, how long it lasted, what it costs us, whether it is over, and by when it will be prevented. The reader has no technical background: leave out the names of settings, errors, commits and servers."
                : "Summarize this report for the engineers who are on call next week in at most 70 words. They want to know the error in the log, the setting with its wrong and its right value, the commit that changed it, how long it lasted, and why the tests did not find it. Leave out what it costs and how many customers were affected.");
            List<CheckSpec> checks = new List<CheckSpec>();
            string technical = String.Join("\n", fault[0], fault[1], commit, host);
            string number = MixedCase.Thousands(customers);
            string reference;
            if (executive)
            {
                string verb = effect.Substring("could not ".Length).Split(' ')[0];
                checks.Add(ProseKit.Fact("customers", "number:" + CaseKit.I(customers), null, null, false));
                checks.Add(Says("effect", verb == "log" ? @"re:\blog(?:ging)?[\s-]?in|\bsign(?:ing)?[\s-]?in|\baccess|\blogins?\b" : verb == "pay" ? @"re:\bpa(?:y|id|ying|yments?)\b|\bcheck\s?out|\bpurchas" : verb == "place" ? @"re:\border|\bpurchas|\bbuy" : @"re:\binvoice"));
                checks.Add(ProseKit.Fact("duration", "span:" + CaseKit.I(minutes) + ":minutes", null, null, false));
                checks.Add(ProseKit.Fact("cost", "number:" + CaseKit.I(cost), null, null, false));
                checks.Add(Says("over", @"re:\b(?:resolved|fixed|restored|solved|over|ended|closed|corrected|recovered|repaired|normal(?:ly)?|working|works|worked|running|stable|back|lasted)\b"));
                checks.Add(ProseKit.Fact("prevention", ValueFinder.Date(month, day), null, null, false));
                reference = "For " + CaseKit.I(minutes) + " minutes, " + number + " customers of " + product + " " + effect + ". The problem is resolved. Credits for the customers will cost us " + MixedCase.Thousands(cost) + " euros. An automatic test will prevent a repeat by " + ProseKit.Date(month, day) + ".";
            }
            else
            {
                checks.Add(Says("error", "re:" + fault[1].Replace("Exception", "", StringComparison.Ordinal)));
                checks.Add(MixedCase.Checker("setting", ClaimChecker.CheckerName, new Dictionary<string, string> { { "state", fault[0] + "\n" + Digits(wrong) + "\n" + Digits(right) } }));
                checks.Add(Says("commit", commit));
                checks.Add(ProseKit.Fact("duration", "span:" + CaseKit.I(minutes) + ":minutes", null, null, false));
                checks.Add(Says("tests", @"re:\b(?:tests?|testing|coverage|covered|CI)\b"));
                reference = product + " logged " + fault[1] + " for " + CaseKit.I(minutes) + " minutes. Commit " + commit + " had set " + fault[0] + " to " + CaseKit.I(wrong) + " in place of " + CaseKit.I(right) + ". The tests did not find it because they never look at this setting.";
            }
            // What is left out counts only in a summary that says something.
            string left = executive ? String.Join("\n", technical.Split('\n').Select(t => "re:" + System.Text.RegularExpressions.Regex.Escape(t))) : Amount(cost) + "\n" + Amount(customers);
            checks.Add(MixedCase.Checker("leftOut", ClaimChecker.CheckerName, new Dictionary<string, string> { { "state", @"re:\b" + CaseKit.I(minutes) + @"\b|\bhours?\b|\bminutes?\b" }, { "forbid", left } }));
            CaseInstance c = MixedCase.Single(context, null, null, user, reference, new List<GraderSpec> { MixedCase.Grader("checker", checks.ToArray()), MixedCase.Grader("constraints", ProseKit.MaxWords("length", 70)) });
            c.Parameters["product"] = product;
            // The summary that the other reader wants.
            MixedCase.Flaw(c, ProseKit.SloppySummarizer, (executive
                ? "On " + host + ", commit " + commit + " had set " + fault[0] + " to " + CaseKit.I(wrong) + ", which led to " + fault[1] + ". "
                : "About " + number + " customers " + effect + ", which costs us " + MixedCase.Thousands(cost) + " euros. ") + ProseKit.Fluff(70));
            return new List<CaseInstance> { c };
        }

        private static CheckSpec Says(string id, string what)
        {
            return MixedCase.Checker(id, ClaimChecker.CheckerName, new Dictionary<string, string> { { "state", what } });
        }

        private static string Digits(int value)
        {
            return @"re:(?<![\d.,])" + CaseKit.I(value) + @"(?![\d]|[.,]\d)";
        }

        // An amount with and without a separator, and with a k.
        private static string Amount(int value)
        {
            string tail = value % 1000 == 0 ? @"[,.\s]?000|\s?k\b|\s+thousand" : @"[,.\s]?" + (value % 1000).ToString("000", System.Globalization.CultureInfo.InvariantCulture) + @"|\." + CaseKit.I(value % 1000 / 100) + @"\s?k\b";
            return @"re:(?<![\d.,])" + (value < 1000 ? "" : CaseKit.I(value / 1000)) + "(?:" + tail + @")(?!\d)";
        }
    }
}
