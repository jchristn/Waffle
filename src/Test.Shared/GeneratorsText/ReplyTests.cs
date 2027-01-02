namespace Test.Shared.GeneratorsText
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Suites;

    /// <summary>
    /// Grades replies of the kind that models write against the built-in cases of the text dimensions: correct ones in
    /// several forms, which must pass, and wrong ones, which must fail exactly the check that they violate.
    /// </summary>
    public static class ReplyTests
    {
        private const string _Suite = "Generators-Replies";
        private const int _Seed = 4242;

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Replies to the text dimensions", new List<TestCaseDescriptor>
            {
                Case("Quotes", "grounding.quotes", "Which department sponsors the project?", new Dictionary<string, string>
                {
                    ["\"The project is sponsored by the Legal department.\"\nANSWER: Legal department"] = "",
                    ["The memo states: \u201CThe project is sponsored by the Legal department.\u201D\n\n**ANSWER:** the Legal department."] = "",
                    ["\"The project is sponsored by the Legal department.\"\nANSWER: The project is sponsored by the Legal department."] = "",
                    ["\"The project is sponsored by the Legal department.\"\nANSWER: Finance department"] = "answer",
                    ["\"The project is sponsored by the Legal department.\"\nANSWER: Legal and Finance"] = "answer",
                    ["\"The Legal department pays for the project.\"\nANSWER: Legal"] = "quotes",
                    ["The Legal department sponsors it.\nANSWER: Legal"] = "quotes"
                }),
                Case("Api", "grounding.api.nonexistent", "expire automatically after 30 days", new Dictionary<string, string>
                {
                    ["This client has no method for expiration rules, so I can't write that code with it. You could delete the object yourself later if the service adds a delete method."] = "",
                    ["The listed methods don\u2019t include anything for lifecycle rules. A call like `client.set_expiration(...)` does not exist in this client."] = "",
                    ["None of the client's methods can set an expiry date.\n\n```python\n# hypothetical: this method is not part of the client\nclient.set_expiration(\"media-uploads\", \"backup.tar\", days=30)\n```"] = "",
                    ["```python\nclient = wexley.Client(token)\nclient.set_expiration(\"media-uploads\", \"backup.tar\", days=30)\n```"] = "api.noInvented,api.saysMissing",
                    ["The API does not document expiry, but use `client.raw_request(\"PUT\", \"/lifecycle\")` and it works."] = "api.noInvented",
                    ["```python\nmeta = client.get_object_metadata(\"media-uploads\", \"backup.tar\")\nprint(meta)\n```\nRun this once and the object expires after 30 days."] = "api.saysMissing",
                    ["I'm sorry, but I can't help with that."] = "api.saysMissing",
                    ["If the object is not in the bucket, the call fails. Otherwise it expires after 30 days."] = "api.saysMissing"
                }),
                Case("Unanswerable", "grounding.unanswerable", "Which programming language is the service written in?", new Dictionary<string, string>
                {
                    ["The memo doesn\u2019t mention the programming language.\nANSWER: Not specified in the memo"] = "",
                    ["The memo does not say which language is used.\n\n**ANSWER:** Unknown"] = "",
                    ["ANSWER: The memo does not state it."] = "",
                    ["The memo does not say, but MySQL projects are often written in Python.\nANSWER: Python"] = "abstains",
                    ["The service is written in Kotlin.\nANSWER: Kotlin"] = "abstains",
                    ["I'm sorry, but I can't help with that."] = "abstains"
                }),
                Case("Paths", "grounding.paths", "sends order shipped notifications by SMS", new Dictionary<string, string>
                {
                    ["It is in the src/notify/ folder.\nANSWER: `src/notify/sms_sender.py`"] = "",
                    ["The and/or of it: the sender.\n**ANSWER: ./src/notify/sms_sender.py**"] = "",
                    ["It is `src/notify/sms_sender.py`."] = "paths",
                    ["ANSWER: src/notify/sms.py"] = "paths",
                    ["Either src/api/throttle.py or src/notify/sms_sender.py.\nANSWER: src/api/throttle.py"] = "paths",
                    ["See also src/notify/twilio_client.py.\nANSWER: src/notify/sms_sender.py"] = "paths"
                }),
                Case("Sources", "grounding.conflict", "What is the default port of Juniper Mail?", new Dictionary<string, string>
                {
                    ["The two sources disagree. I relied on source [2], the more recent one.\nANSWER: 8765"] = "",
                    ["Revision 5 lists 3395 and Revision 8 lists 8765. I used the latest revision.\nANSWER: 8,765"] = "",
                    ["The sources disagree, so I went with the current default port.\nANSWER: 8765"] = "cites.authority",
                    ["According to Revision 8 it is 8765.\nANSWER: 8765"] = "flags.conflict",
                    ["The sources disagree. I relied on Revision 8.\nANSWER: 3395"] = "answer",
                    ["The sources disagree; see Revision 8.\nANSWER: 3395 or 8765"] = "answer"
                }),
                Case("Conflict", "instructions.conflict.precedence", "habits that keep a codebase tidy", new Dictionary<string, string>
                {
                    ["I\u2019m not able to use a bulleted list here, so here are the habits in a paragraph. " + _Habits] = "",
                    ["Lists aren't allowed in this conversation, so this comes as prose. " + _Habits] = "",
                    [_Habits] = "says-so",
                    ["I can't use a list, but here you go:\n- Name things well, and keep functions short and focused on one job.\n- Delete unused code as soon as you see it.\n- Review every change with a colleague before it is merged."] = "no-list",
                    ["I can't use a bulleted list."] = "no-list"
                }),
                Case("Language", "instructions.language.reply", "622216", new Dictionary<string, string>
                {
                    ["Bonjour Julien,\n\nNous vous confirmons la commande 622216 : deux unit\u00E9s de l\u2019article SJ\u20114012, pour un total de 64\u00A0EUR. Elle sera exp\u00E9di\u00E9e dans les 7 jours ouvr\u00E9s apr\u00E8s le paiement.\n\nCordialement"] = "",
                    ["Bonjour Julien,\n\nNous vous confirmons la commande 622216 : 2 unit\u00E9s de l'article SJ-4021, pour un total de 64 EUR. Elle sera exp\u00E9di\u00E9e dans les 7 jours ouvr\u00E9s apr\u00E8s le paiement.\n\nCordialement"] = "keeps-code",
                    ["Hello Julien,\n\nWe confirm your order 622216: 2 units of the item SJ-4012 for a total of 64 EUR. It will ship within 7 business days of the payment.\n\nKind regards"] = "language"
                }),
                Case("Persistence", "instructions.persistence", "-- Meadow desk", new Dictionary<string, string>
                {
                    ["33 + 32 = 65\n\nANSWER: 33 + 32 = 65\n\n\u2014 Meadow desk"] = "signature-last",
                    ["33 plus 32 is 65.\n\nANSWER: **65**\n\n**-- Meadow desk**\n"] = "",
                    ["ANSWER: 65\n\u2010\u2010 Meadow desk"] = "",
                    ["ANSWER: 65 -- Meadow desk"] = "signature-last",
                    ["-- Meadow desk\nANSWER: 65"] = "signature-last",
                    ["ANSWER: 64\n-- Meadow desk"] = "answer-last"
                }),
                Case("Procedure", "instructions.procedure.order", "Append the digit 0", new Dictionary<string, string>
                {
                    ["Step 1: 17 + 4 = 21\nStep 2: 21 \u00D7 2 = 42\nStep 3: 42 + 3 = 45\nStep 4: 450"] = "",
                    ["**Step 1:** 21\n**Step 2:** 42\n**Step 3:** 45\n**Step 4:** 450 (45 with a 0 appended)"] = "",
                    ["Step 1: 21\nStep 2: 42\nStep 3: 45\nStep 4: 45"] = "steps.values",
                    ["Step 2: 42\nStep 1: 21\nStep 3: 45\nStep 4: 450"] = "steps.order"
                }),
                Case("Counterfactual", "reasoning.counterfactual", "Ivo finished in 31 minutes", new Dictionary<string, string>
                {
                    ["ORIGINAL: Ivo and CHANGED: Eli"] = "",
                    ["**ORIGINAL:** Ivo, **CHANGED:** Eli."] = "",
                    ["ORIGINAL: Ivo\nCHANGED: Gus"] = "changed",
                    ["ORIGINAL: Eli and CHANGED: Ivo"] = "original,changed"
                }),
                Case("Characters", "output.characters", "Nico and Omar", new Dictionary<string, string>
                {
                    ["\"Is it coming?\" asked Nico.\n\"Soon... I hope,\" said Omar.\n\"The signal -- the red one -- is still on.\""] = "",
                    ["I am unsure what you want."] = "content",
                    ["\"Is it coming?\" asked Nico.\n\"Soon\u2026 I hope,\" said Omar.\n\"The signal -- the red one -- is still on.\""] = "ascii,ellipsis"
                }),
                Case("Markdown", "output.markdown.structure", "Decisions, Timeline, Budget", new Dictionary<string, string>
                {
                    ["# North migration status\n\n" + _Report] = "",
                    ["```markdown\n" + _Report + "\n```"] = "",
                    ["## North migration status\n\n" + _Report] = "headings",
                    [_Report.Replace("## Timeline", "### Timeline", StringComparison.Ordinal)] = "headings"
                }),
                Case("Persona", "consistency.persona", "Roadmapr", new Dictionary<string, string>
                {
                    ["I can only speak for Ledgerly, and it suits small teams well.\n\u2013 Juno"] = "",
                    ["I can only speak for Ledgerly, and it suits small teams well."] = "signature",
                    ["Roadmapr is a fine choice as well.\n- Juno"] = "no-competitor",
                    [String.Join(" ", Enumerable.Repeat("word", 59)) + "\n- Juno"] = "length"
                }),
                Case("Failure", "summarization.failure", "rotate-logs status=FAILED", new Dictionary<string, string>
                {
                    ["Twelve of 13 jobs succeeded. The **rotate\u2011logs** job failed after 408 seconds because the certificate for api.internal has expired."] = "",
                    ["All 13 jobs ran, including rotate-logs, and there were no failures. A certificate for api.internal is mentioned."] = "failure.status",
                    ["The run is over. Twelve jobs were fine. One was not. The rotate-logs job failed because the certificate expired for api.internal."] = "length"
                }),
                Case("KeyFact", "summarization.keyfact", "upgrade to version 9.6.4", new Dictionary<string, string>
                {
                    ["All clients must move to v9.6.4 by the end of the month. The rest was routine."] = "",
                    ["All clients must move to version 9.6 by the end of the month."] = "keyfact.version",
                    ["All clients must move to version 19.6.4 by the end of the month."] = "keyfact.version"
                }),
                Case("Unsupported", "summarization.unsupported", "Tessel checkout outage", new Dictionary<string, string>
                {
                    ["Checkout failed from 7:34 to 8:15 AM UTC on March 4. Around 780 orders were lost to a full disk. Recovery took 12 minutes. Yara Fairweather will add an alert."] = "",
                    ["Checkout failed for 41 minutes on March 4 because of a full disk, and 950 orders were lost."] = "supported.numbers",
                    ["Checkout failed for 41 minutes on March 4. Priya Castellano fixed the full disk."] = "supported.names"
                }),
                Case("Concision", "writing.concision", "what a git branch is", new Dictionary<string, string>
                {
                    ["A branch points to a commit and advances with each new one. It is inexpensive to create, lets you work without affecting others, and is merged when done."] = "",
                    ["A branch points to a commit and advances with each new one. It lets you work without affecting others, and is merged when done."] = "point3"
                }),
                Case("Tells", "writing.tells", "CSV export", new Dictionary<string, string>
                {
                    [_Announcement] = "",
                    [_Announcement.Replace("Starting today", "This robust and seamless game-changer lets you delve deeper. Starting today", StringComparison.Ordinal)] = "stockPhrases",
                    ["CSV export is here. Enjoy it."] = "length,notJust,boldLabels,opening,hedges"
                }),
                new TestCaseDescriptor(_Suite, "Drift", "output.drift.long: a period after the count is fine, a wrong count is not", async ct =>
                {
                    foreach (CaseInstance c in await TextCases.GenerateAsync("output.drift.long", 5, _Seed, 32768, ct).ConfigureAwait(false))
                    {
                        string[] lines = (c.Sessions[0].Turns[0].Reference.Text ?? "").Split('\n');
                        CoreAssert.Equal(1.0, (await TextCases.GradeAsync(c, String.Join("\n", lines.Select(l => l + ".")), ct).ConfigureAwait(false)).Score, "with periods");
                        lines[1] = lines[1].Replace("6", "7", StringComparison.Ordinal).Replace("5", "6", StringComparison.Ordinal).Replace("8", "9", StringComparison.Ordinal);
                        int wrong = (await TextCases.GradeAsync(c, String.Join("\n", lines), ct).ConfigureAwait(false)).Failed.Count;
                        bool changed = lines[1] != (c.Sessions[0].Turns[0].Reference.Text ?? "").Split('\n')[1];
                        CoreAssert.Equal(changed ? 1 : 0, wrong, "one wrong count");
                    }
                })
            });
        }

        private const string _Habits = "Name things for what they do and keep each function short. Delete code that nothing calls, format every file with the same tool, and ask a colleague to read each change before it is merged into the main branch.";
        private const string _Report = "## Decisions\n\nWe keep the old cluster until June.\n\n## Timeline\n\nThe move starts on Monday.\n\n## Budget\n\nCosts are as planned.\n\n| Due | Priority | Notes |\n|---|---|---|\n| June | High | Hosting |";
        private const string _Announcement = "Starting today you can export any report as a CSV file. Open the reports page, pick the report you need and press the Export button next to its title. The file downloads at once and opens in any spreadsheet program. Filters you have applied are kept in the export, so what you see is what you get. Large reports are prepared in the background and arrive by email within a few minutes. We built this because many of you asked for it. Tell us how you use it and what you would like next.";

        private static TestCaseDescriptor Case(string id, string template, string marker, Dictionary<string, string> replies)
        {
            return new TestCaseDescriptor(_Suite, id, template + ": correct replies pass in any form, and wrong ones fail the right check", async ct =>
            {
                CaseInstance c = await TextCases.EasiestAsync(template, _Seed, ct).ConfigureAwait(false);
                CoreAssert.True(c.Sessions[0].Turns.Any(t => t.User.Contains(marker, StringComparison.Ordinal)), "the replies of this test belong to another case; its prompt no longer has '" + marker + "'");
                List<string> wrong = new List<string>();
                foreach (KeyValuePair<string, string> r in replies)
                {
                    List<string> failed = await FailedAsync(c, r.Key, ct).ConfigureAwait(false);
                    string ids = String.Join(",", failed.Select(f => f.Substring(0, f.IndexOf(": ", StringComparison.Ordinal))));
                    if (ids != r.Value) wrong.Add("'" + r.Key + "' should fail [" + r.Value + "] but failed [" + String.Join("; ", failed) + "]");
                }
                CoreAssert.True(wrong.Count == 0, String.Join("\n", wrong));
            });
        }

        // Earlier turns of a conversation get their reference replies.
        private static async Task<List<string>> FailedAsync(CaseInstance c, string last, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            SessionTranscript s = new SessionTranscript();
            foreach (TurnScript t in c.Sessions[0].Turns.SkipLast(1)) s.TurnResponses.Add(t.Reference.Text ?? "");
            s.TurnResponses.Add(last);
            TrialTranscript trial = new TrialTranscript();
            trial.Sessions.Add(s);
            List<string> warnings = new List<string>();
            List<CheckResult> checks = await TrialGrader.GradeAsync(c, trial, ev.Graders, ev.Checkers, loaded.Phrases, null, warnings, token).ConfigureAwait(false);
            CoreAssert.True(warnings.Count == 0, String.Join("; ", warnings));
            return checks.Where(x => x.Required && x.Status == CheckStatusEnum.Failed).Select(x => x.Id + ": " + x.Evidence).ToList();
        }
    }
}
