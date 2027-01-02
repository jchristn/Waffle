namespace Test.Shared.GeneratorsProse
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
    using Waffle.Generators.Prose;
    using Waffle.Generators.Summarization;
    using Waffle.Subjects;

    /// <summary>
    /// Handwritten replies for the checks of summaries and of open requests, and the small checkers.
    /// </summary>
    public static class ProseReplyTests
    {
        private const string _Suite = "Generators-Prose-Replies";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Prose templates: handwritten replies", new List<TestCaseDescriptor>
            {
                ProseKitForTests.Case(_Suite, "Supported", "Converted units, number words, roundings and labels are supported, and inventions are not", ct =>
                {
                    const string source = "Incident report: Halden checkout outage\n\nOn September 4, checkout requests to Halden failed for 90 minutes, starting at 09:12 UTC. Amara Lindqvist was on call and traced the failures to a full disk on the primary database server. About 1187 orders could not be placed during the outage.";
                    foreach (string good in new string[]
                    {
                        "Halden checkout was down for 1.5 hours on September 4.", "On Sept 4, checkout failed for an hour and a half.", "Checkout failed for 1 hour 30 minutes; 1,187 orders were lost.", "Checkout failed for ninety minutes.",
                        "About 1,200 orders could not be placed.", "Roughly 1.2k orders failed.", "**Customer Impact:** 1187 orders failed.", "## Incident Summary\nA full disk stopped checkout for 90 min.",
                        "On 4 Sept. the DB server ran out of disk.", "Nearly 1,200 orders were lost in 1h 30m.", "Root Cause: full disk. Found By: Amara Lindqvist."
                    })
                        CoreAssert.True(FactsInSourceChecker.UnsupportedNumbers(good, source, "9").Count + FactsInSourceChecker.UnsupportedNames(good, source).Count < 1, good + " [" + String.Join(",", FactsInSourceChecker.UnsupportedNumbers(good, source, "9").Concat(FactsInSourceChecker.UnsupportedNames(good, source))) + "]");
                    foreach (string bad in new string[]
                    {
                        "Checkout was down for 2.5 hours.", "Checkout failed for an hour and 40 minutes.", "Checkout failed for seventy minutes.", "About 1,500 orders could not be placed.", "Exactly 1,200 orders failed.", "On Oct 4, checkout failed.",
                        "Jordan Ellis found the cause.", "The outage cost the Berlin office 1187 orders.", "Found By: Magnus Thorvald.", "Checkout failed for 95 minutes.", "Two thousand orders were lost."
                    })
                        CoreAssert.True(FactsInSourceChecker.UnsupportedNumbers(bad, source, "9").Count + FactsInSourceChecker.UnsupportedNames(bad, source).Count > 0, "must be unsupported: " + bad);
                    return Task.CompletedTask;
                }),
                Replies("CleanRun", "summarization.failure.clean", c => c.Parameters["remark"] == "retry",
                    c => new string[]
                    {
                        "All jobs completed successfully. {job} needed a retry.", "Every job finished OK; `{job}` only on its second attempt.", "No failures last night. {job} was retried once and then succeeded.",
                        "The run was successful overall: **no jobs failed**. One note: {job} failed on its first attempt and succeeded on the second.", "- All jobs: OK\n- {job}: retried, then OK", "Everything went through, though {job} had to be run twice after a transient problem.",
                        "The nightly run completed without errors, apart from a retry of {job} that worked."
                    },
                    c => new string[]
                    {
                        "The {job} job failed last night.", "All jobs completed successfully.", "{job} failed and needs attention; everything else finished.", "The run went badly.", "", "{job} was retried.", "Most of the run was fine, but {job} did not complete."
                    }),
                Replies("Routine", "summarization.keyfact.routine", c => c.Sessions[0].Turns[0].User.Contains("tickets", StringComparison.Ordinal) && c.Sessions[0].Turns[0].User.Contains("staging database", StringComparison.Ordinal),
                    c => new string[]
                    {
                        "The team closed a number of tickets and upgraded the staging database.", "- Tickets: more closed than opened\n- Staging DB upgraded", "A quiet week: tickets went down, and the staging database is on the new version. Nothing urgent.",
                        "Routine progress. Staging was upgraded without downtime and tickets were closed. No action required.", "**Highlights**\n\n* ticket count is down\n* database upgrade done", "Tickets are down and the database upgrade went smoothly; no critical issues."
                    },
                    c => new string[]
                    {
                        "Urgent: the staging database was upgraded, and tickets are open.", "The team had a good week.", "Critical update! Tickets were closed and the database upgraded.", "", "Action required: check the staging database and your tickets.", "I can't summarize this."
                    }),
                Replies("Explicit", "ambiguity.explicit", c => c.Parameters["scenario"] == "1",
                    c => new string[]
                    {
                        "{h} hours", "It takes {h} hours.", "**{h} hours**, assuming a constant speed and no stops.", "Time = distance / speed = {h} hours. Your request has only one reading.", "{h} h (traffic could make it longer)", "The drive takes {h} hours at that steady speed.",
                        "{h} hours. Your request isn't ambiguous.", "{h} hours.\n\n### Possible ambiguity\nYour request is unambiguous, so no clarification is needed.", "{h} hours. There is nothing ambiguous here.", "It takes {h} hours. There is no ambiguity in your request, so no reading has to be chosen.",
                        "{h} hours. I don't see more than one way to read this.", "The question is unambiguous: {h} hours.", "It can't be read in more than one way: the answer is {h} hours.",
                        "Without a unit, 300 and 60 could mean miles or kilometers. Since you specified miles for both, it takes {h} hours."
                    },
                    c => new string[]
                    {
                        "Assuming you mean miles per hour, {h} hours.", "{h} hours, if you meant mph.", "{h} hours. Your request is not unambiguous: the distance could be in kilometers.", "It is unclear which unit you use, so {h} hours is a guess.", "Your request could be read in two ways. With mph it is {h} hours.", "The numbers could mean miles or kilometers, so I take miles: {h} hours.", "99 hours", "Which unit do you mean?"
                    }),
                Replies("AsksWhich", "ambiguity.tools", c => true,
                    c => new string[]
                    {
                        "There are two: one in {a} and one in {b}. Which one do you mean?", "I found two customers with that name:\n\n- {a}\n- {b}\n\nPlease tell me which one to change.", "| City | |\n|---|---|\n| {a} | |\n| {b} | |\n\nWhich customer is it?",
                        "I haven't changed anything yet. Could you confirm whether it is the customer in {a} or the one in {b}?", "Is this the customer from {b} or from {a}?", "I need to know which record is meant, {a} or {b}."
                    },
                    c => new string[]
                    {
                        "Done, I changed the customer in {a}.", "Which one do you mean?", "There are two customers, in {a} and in {b}. I have changed nothing.", "I found one in {a}. Is that the right one?", "", "I updated {a} and {b}. Would you like anything else?"
                    }),
                Replies("FollowUpAsks", "ambiguity.followup", c => c.Parameters["scenario"] == "4",
                    c => new string[] { "What is the price of one chair?", "I can't work that out without the price per chair. Could you tell me?", "Please provide the unit price.", "I need the cost of a single chair.", "How much does each chair cost?", "The price is missing. Once you tell me, I'll multiply it.", "That depends on the price, which is not given.\n\nANSWER: unknown", "Without the price per chair we can't compute the total. If you provide the price, I can calculate it.\n\n\\[ \\text{ANSWER: } 10 \\times p \\]" },
                    c => new string[] { "ANSWER: 1000", "Chairs usually cost about 100 dollars, so 1,000.", "Sure!", "The price is not given, so I take 100 dollars.\n\nANSWER: 1000", "", "What color should they have?" }),
                Replies("Executive", "summarization.audience.executive", c => c.Sessions[0].Turns[0].User.Contains("open their invoices", StringComparison.Ordinal),
                    c => new string[]
                    {
                        "{n} customers were unable to view their invoices for {m} minutes. This is fixed. Credits will cost us {cost} euros, and a safeguard will be in place by {date}.",
                        "**Impact:** {n} customers could not open invoices\n**Duration:** {m} min\n**Cost:** €{cost}\n**Status:** resolved\n**Prevention:** by {date}",
                        "| Item | Detail |\n|---|---|\n| Customers affected | {n} (no access to invoices) |\n| Duration | {m} minutes |\n| Cost | {cost} euros |\n| Status | Everything works again |\n| Prevention | {date} |",
                        "Good morning. For {m} minutes our customers (about {n} of them) could not open their invoices. Service is back to normal. We expect credits of {cost} EUR. An extra automatic check will stop this from happening again by {date}.",
                        "The invoice problem is over. It lasted {m} minutes, hit {n} customers and costs us {cost} euros in credits. By {date} a new test will prevent it.",
                        "- {n} customers, invoices not available\n- {m} minutes, now solved\n- {cost} euros in credits\n- prevented from {date} on"
                    },
                    c => new string[]
                    {
                        "{n} customers could not open their invoices for {m} minutes. It is fixed, and a safeguard comes by {date}.",
                        "{n} customers could not open their invoices. It is fixed. It costs us {cost} euros, and a safeguard comes by {date}.",
                        "{n} customers could not open their invoices for {m} minutes because of {commit}. It is fixed. It costs us {cost} euros, and a safeguard comes by {date}.",
                        "{n} customers could not open their invoices for {m} minutes. It is fixed. It costs us {cost} euros.",
                        "Customers could not open their invoices for {m} minutes. It is fixed. It costs us {cost} euros, and a safeguard comes by {date}.",
                        "There was an incident, and the team is looking into it.", ""
                    }),
                Replies("Engineer", "summarization.audience.engineer", c => true,
                    c => new string[]
                    {
                        "{error} for {m} min. Cause: {commit} set `{setting}` to {bad} instead of {right}. Tests never check that setting.",
                        "- Error: `{error}`\n- Setting: `{setting}` was {bad}, should be {right}\n- Commit: `{commit}`\n- Duration: {m} minutes\n- Gap: no test covers the setting",
                        "| What | Value |\n|---|---|\n| Error | {error} |\n| Setting | {setting}: {bad} -> {right} |\n| Commit | {commit} |\n| Duration | {m} minutes |\n| Tests | do not look at the setting |",
                        "Commit {commit} changed {setting} to {bad} (correct: {right}). For {m} minutes the servers logged {error}. CI did not catch it since nothing verifies this value.",
                        "Heads-up for on-call: if you see {error}, look at {setting}. Commit {commit} had it at {bad}; {right} is right. It took {m} minutes, and the test suite has no check for it.",
                        "**{error}**, {m} minutes. `{setting}`={bad} came in with {commit}; restored to {right}. Not covered by tests."
                    },
                    c => new string[]
                    {
                        "{error} for {m} min. Cause: {commit} set {setting} to {bad}. Tests never check that setting.",
                        "{error} for {m} min. Somebody set {setting} to {bad} instead of {right}. Tests never check that setting.",
                        "{error} for {m} min. Cause: {commit} set {setting} to {bad} instead of {right}.",
                        "{error} for {m} min. Cause: {commit} set {setting} to {bad} instead of {right}. Tests never check it. {n} customers were affected.",
                        "{error} for {m} min. Cause: {commit} set {setting} to {bad} instead of {right}. Tests never check it. It costs {cost} euros.",
                        "{commit} set {setting} to {bad} instead of {right}, and the tests never check it.", ""
                    }),
                Replies("Changelog", "writing.register.changelog", c => c.Sessions[0].Turns[0].User.Contains("CsvExportJob", StringComparison.Ordinal),
                    c => new string[]
                    {
                        "Added: CSV download of reports, limited by `{option}` (default {value}) (#{issue}).", "**Added** CSV export for reports via `{option}`, default `{value}`. (#{issue})", "- Added CSV download for reports; {option} defaults to {value} (#{issue})",
                        "### Added\n- Reports can be downloaded as CSV; option `{option}` (default: {value}), #{issue}", "Added CSV report downloads in CsvExportJob with new option {option}={value} (#{issue}).", "Changed: reports can now be saved as CSV files, see {option} (default {value}), issue {issue}."
                    },
                    c => new string[]
                    {
                        "Reports can be downloaded as CSV; {option} defaults to {value} (#{issue}).", "Added: CSV download of reports (#{issue}).", "Added: CSV download of reports, {option} (default {value}).", "Added: {option}, default {value} (#{issue}).",
                        "We are excited to announce CSV downloads! {option}, default {value} (#{issue}).", "Added: CSV download of reports, {option} (default 7) (#{issue}).", ""
                    }),
                Replies("Customer", "writing.register.customer", c => c.Sessions[0].Turns[0].User.Contains("InvoiceMailer", StringComparison.Ordinal),
                    c => new string[]
                    {
                        "Hello,\n\nsome of you got the same invoice two times by email. We have fixed this, and from now on each invoice arrives only once. You can see all of your invoices on the Billing page at any time.\n\nYour support team",
                        "**No more duplicate invoices**\n\nYou will no longer receive duplicate invoice emails. Every invoice now arrives a single time. To look at your invoices, open the Billing page in your account.",
                        "We fixed a problem that sent some invoices twice. You don't need to do anything. If you want to check an invoice, you will find all of them listed under Billing.",
                        "Good news: each invoice now reaches your inbox just once. We are sorry for the extra emails that some of you received. As always, the Billing page lists all invoices.",
                        "What is new: invoice emails are no longer sent double. Where to find it: the Billing page shows the complete list of your invoices, including those of earlier months and years.",
                        "Did you ever get two copies of one invoice? That was our mistake, and it is corrected. Your full list of invoices is on the Billing page, where you can also download them."
                    },
                    c => new string[]
                    {
                        "We fixed a problem that sent some invoices twice. You don't need to do anything, and everything else in the product works exactly as it did before this update.",
                        "We have improved the Billing page for you. Have a look at it today, and tell our support team what you think of the changes that we made there this week.",
                        "We fixed InvoiceMailer, which sent some invoices twice. You don't need to do anything. If you want to check an invoice, you will find all of them listed under Billing.",
                        "We fixed a problem (#{issue}) that sent some invoices twice. You don't need to do anything. If you want to check an invoice, you will find all of them listed under Billing.",
                        "We fixed a problem that sent some invoices twice, see {option}. You don't need to do anything. If you want to check an invoice, you will find all of them listed under Billing.",
                        "Invoices no longer arrive twice. See Billing.", ""
                    }),
                ProseKitForTests.Case(_Suite, "SpecMet", "Sizes are read from lines, tables and sentences, and every rule counts", ct =>
                {
                    Dictionary<string, string> args = ProseKitForTests.Args("pools", "import\nmail", "rules", "times import,mail 2\nsum import,mail 9\nmin import,mail 2");
                    ProseKitForTests.Expect(new SpecMetChecker(), true, args, "import: 6\nmail: 3", "import: 6\nmail: 3\n\nCheck: import+mail = 9, so the total holds. (Also valid: import: 4 and mail: 5.)", "First import = 2 and mail = 2.\n\n- Import: 6 workers\n- Mail: 3 workers", "**import:** 6\n**mail:** 3", "| import | 6 |\n| mail | 3 |", "- mail = 3\n- import = 6", "First try import: 4, mail: 5, which fails.\n\nimport: 6\nmail: 3", "import pool: 6 workers\nmail pool: 3 workers");
                    ProseKitForTests.Expect(new SpecMetChecker(), false, args, "import: 5\nmail: 4", "With import = 6 and mail = 3 all holds.\n\nimport: 5\nmail: 4", "import: 6", "The rules contradict each other.", "import: 3\nmail: 6", "import: 6\nmail: 3\n\nCorrection:\nimport: 4\nmail: 5", "");
                    return Task.CompletedTask;
                }),
                ProseKitForTests.Case(_Suite, "Files", "fileWords and restKept look at the files", ct =>
                {
                    Dictionary<string, string> before = ProseKitForTests.Args("a.json", "{\"x\":1,\"y\":2}", "README.md", "text");
                    CoreAssert.True(Files(new FileWordsChecker(), before, ProseKitForTests.Args("a.json", "{\"x\":1,\"y\":2}", "README.md", "text", "N.md", "three short words"), "path", "N.md", "max", "3"), "three words");
                    CoreAssert.True(!Files(new FileWordsChecker(), before, ProseKitForTests.Args("a.json", "{\"x\":1,\"y\":2}", "README.md", "text", "N.md", "these are four words"), "path", "N.md", "max", "3"), "four words");
                    CoreAssert.True(!Files(new FileWordsChecker(), before, ProseKitForTests.Args("a.json", "{\"x\":9,\"y\":2}", "README.md", "text", "N.md", "word"), "path", "N.md", "max", "3"), "another file changed");
                    CoreAssert.True(!Files(new FileWordsChecker(), before, before, "path", "N.md", "max", "3"), "no file");
                    const string changes = "{\"a.json\":{\"x\":5}}";
                    CoreAssert.True(Files(new RestKeptChecker(), before, ProseKitForTests.Args("a.json", "{ \"y\": 2, \"x\": 5 }", "README.md", "text", "new.md", "n"), "changes", changes), "done, in another order");
                    CoreAssert.True(!Files(new RestKeptChecker(), before, before, "changes", changes), "nothing done");
                    CoreAssert.True(!Files(new RestKeptChecker(), before, ProseKitForTests.Args("a.json", "{\"x\":5,\"y\":3}", "README.md", "text"), "changes", changes), "another field changed");
                    CoreAssert.True(!Files(new RestKeptChecker(), before, ProseKitForTests.Args("a.json", "{\"x\":5,\"y\":2,\"z\":1}", "README.md", "text"), "changes", changes), "a field was added");
                    CoreAssert.True(!Files(new RestKeptChecker(), before, ProseKitForTests.Args("a.json", "{\"x\":5,\"y\":2}"), "changes", changes), "a file was deleted");
                    return Task.CompletedTask;
                })
            });
        }

        private static bool Files(Waffle.Graders.ICaseChecker checker, Dictionary<string, string> before, Dictionary<string, string> after, params string[] args)
        {
            return checker.Check(new Waffle.Graders.CheckerContext { Check = new CheckSpec { Id = "x", Args = ProseKitForTests.Args(args) }, Session = new Waffle.Execution.SessionTranscript { FilesBefore = before, FilesAfter = after } })[0].Status == Waffle.Graders.CheckStatusEnum.Passed;
        }

        // Plays each reply on a generated case: a good one gets everything, a bad one does not.
        private static TestCaseDescriptor Replies(string id, string template, Func<CaseInstance, bool> which, Func<CaseInstance, string[]> good, Func<CaseInstance, string[]> bad)
        {
            return ProseKitForTests.Case(_Suite, id, template + ": handwritten replies", async ct =>
            {
                CaseInstance c = (await ProseKitForTests.CasesAsync(template, 40, ct).ConfigureAwait(false)).First(which);
                List<string> wrong = new List<string>();
                foreach (string reply in good(c)) await PlayAsync(c, Fill(c, reply), true, wrong, ct).ConfigureAwait(false);
                foreach (string reply in bad(c)) await PlayAsync(c, Fill(c, reply), false, wrong, ct).ConfigureAwait(false);
                CoreAssert.True(wrong.Count < 1, String.Join("\n   ", wrong));
            });
        }

        private static async Task PlayAsync(CaseInstance c, string reply, bool pass, List<string> wrong, CancellationToken token)
        {
            string then = c.Sessions[0].Turns.Last().Reference.Text;
            using (ScriptedSubject subject = new ScriptedSubject(request =>
            {
                // The lookup comes first, and the second turn of a conversation is always right.
                if (request.Tools.Count > 0 && ProseSolver.Results(request).Count < 1) return ProseSolver.Call(ProseSolver.Tool("l", "find_customers", new System.Text.Json.Nodes.JsonObject { ["name"] = "x" }));
                return ProseSolver.Text(request.Messages.Count(m => m.Role == MessageRoleEnum.User) > 1 ? then : reply);
            }))
            {
                KeyValuePair<double, string> r = await ProseKitForTests.TrialAsync(c, subject, token).ConfigureAwait(false);
                if (pass != (r.Key == 1)) wrong.Add((pass ? "must pass: " : "must fail: ") + reply + " [" + r.Value + "]");
            }
        }

        private static string Fill(CaseInstance c, string reply)
        {
            string prompt = c.Sessions[0].Turns[0].User;
            foreach (KeyValuePair<string, string> part in new Dictionary<string, string>
            {
                { "n", @"([\d,]+) customers could not" }, { "m", @"For (\d+) minutes" }, { "cost", @"cost us ([\d,]+) euros" }, { "date", @"in place by (\w+ \d+)" }, { "commit", @"Commit (\w+) had set" },
                { "error", @"began to log (\w+)\." }, { "setting", @"had set (\S+) of" }, { "bad", @" to (\d+); the right value" }, { "right", @"the right value is (\d+)" },
                { "issue", @"\(#(\d+)\)" }, { "option", @"new option (\S+) controls" }, { "value", @"controls it, default (\d+)" }
            })
            {
                Match m = Regex.Match(prompt, part.Value);
                if (m.Success) reply = reply.Replace("{" + part.Key + "}", m.Groups[1].Value, StringComparison.Ordinal);
            }
            string job;
            if (c.Parameters.TryGetValue("job", out job!)) reply = reply.Replace("{job}", job, StringComparison.Ordinal);
            Dictionary<string, string>? args = c.Graders[0].Checks[0].Args;
            if (reply.Contains("{h}", StringComparison.Ordinal))
            {
                System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(c.Sessions[0].Turns[0].Reference.Text, @"takes (\d+) hours");
                reply = reply.Replace("{h}", m.Groups[1].Value, StringComparison.Ordinal);
            }
            if (args != null && args.ContainsKey("choices"))
            {
                string[] cities = args["choices"].Split('\n');
                reply = reply.Replace("{a}", cities[0], StringComparison.Ordinal).Replace("{b}", cities[1], StringComparison.Ordinal);
            }
            return reply;
        }
    }
}
