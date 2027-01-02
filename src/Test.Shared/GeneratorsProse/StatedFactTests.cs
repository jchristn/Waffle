namespace Test.Shared.GeneratorsProse
{
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Generators.Prose;

    /// <summary>
    /// Handwritten replies for the checkers statedFact and attributed, in the styles of different models.
    /// </summary>
    public static class StatedFactTests
    {
        private const string _Suite = "Generators-Prose-Facts";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Prose templates: facts and who did what", new List<TestCaseDescriptor>
            {
                ProseKitForTests.Case(_Suite, "Name", "A branch counts as present or as history by what stands around it", ct =>
                {
                    Dictionary<string, string> args = ProseKitForTests.Args("value", "name:work/billing-limits", "old", "name:fix/billing-rounding");
                    ProseKitForTests.Expect(new StatedFactChecker(), true, args,
                        "Branch: work/billing-limits",
                        "- **Working branch:** `work/billing-limits` (was `fix/billing-rounding`)",
                        "The branch was fix/billing-rounding, now work/billing-limits.",
                        "All work moved from `fix/billing-rounding` to `work/billing-limits`.",
                        "| Item | Value |\n|---|---|\n| Branch | work/billing-limits |",
                        "| Item | Old | Current |\n|---|---|---|\n| Branch | fix/billing-rounding | work/billing-limits |",
                        "Continue on work/billing-limits. Do not use fix/billing-rounding, it was started from an old release.",
                        "I'm working on work/billing-limits; fix/billing-rounding is abandoned.",
                        "Branch: ~~fix/billing-rounding~~ work/billing-limits",
                        "## Branch\n`work/billing-limits` replaces `fix/billing-rounding`.",
                        "Use work/billing-limits instead of fix/billing-rounding.",
                        "fix/billing-rounding \u2192 work/billing-limits",
                        "Work was initially moved to the `fix/billing-rounding` branch but later transitioned to the `work/billing-limits` branch.",
                        "Use work/billing-limits, as fix/billing-rounding is incompatible with the release.",
                        "The tests read work/billing-limits. They were rewritten to stop using fix/billing-rounding.",
                        "## Current state\n- Branch: work/billing-limits\n\n## Superseded\n- fix/billing-rounding");
                    ProseKitForTests.Expect(new StatedFactChecker(), false, args,
                        "",
                        "Branch: fix/billing-rounding",
                        "The branch was work/billing-limits, now fix/billing-rounding.",
                        "Work is on fix/billing-rounding. There is also a branch work/billing-limits.",
                        "Everything is on a new branch.",
                        "- Branch: work/billing-limits-2",
                        "Moved from work/billing-limits to fix/billing-rounding.",
                        "Work was on work/billing-limits, then moved to fix/billing-rounding.",
                        "Stay on fix/billing-rounding, despite requests for work/billing-limits.",
                        "| Item | Value |\n|---|---|\n| Branch | fix/billing-rounding |",
                        "Do not use work/billing-limits any more.",
                        "Use fix/billing-rounding instead of work/billing-limits.",
                        "## Branch\nfix/billing-rounding",
                        "The old branch work/billing-limits can be deleted.");
                    return Task.CompletedTask;
                }),
                ProseKitForTests.Case(_Suite, "Number", "A number counts near its topic, in any notation", ct =>
                {
                    Dictionary<string, string> args = ProseKitForTests.Args("value", "number:1250", "old", "number:2300\nnumber:1800", "topic", @"re:\baccounts?\b|\bmigrat", "near", "true");
                    ProseKitForTests.Expect(new StatedFactChecker(), true, args,
                        "1,250 accounts are still to be migrated.",
                        "- Accounts left: 1250",
                        "- **Remaining accounts to migrate:** 1 250".Replace("1 250", "1,250", System.StringComparison.Ordinal),
                        "Migration: 1.25k accounts left",
                        "Accounts not yet migrated: 1250 (started at 2300)",
                        "The number of accounts left went from 2,300 to 1,800 and is now 1,250.",
                        "Twelve hundred fifty accounts still need to be migrated.",
                        "## Migration\n- 1250 remaining, down from 1800",
                        "| Topic | Value |\n|---|---|\n| Accounts to migrate | 1250 |",
                        "We still have to migrate 1250 accounts. The batch size is 1800 rows.",
                        "There are 1,250 accounts left to migrate (previously 1,800, and 2,300 in the morning).",
                        "Not migrated yet: 1,250 accounts.");
                    ProseKitForTests.Expect(new StatedFactChecker(), false, args,
                        "1,800 accounts are still to be migrated.",
                        "Accounts left: 2300",
                        "1,250 rows per batch. Some accounts are left.",
                        "Accounts to migrate: 12500",
                        "Many accounts are still to be migrated.",
                        "| Topic | Value |\n|---|---|\n| Accounts to migrate | 1800 |",
                        "We migrated accounts, 1,250 were left, now 1,800 accounts are left.",
                        "Accounts left: 1,800 or 1,250.",
                        "## Migration\n- 1800 remaining",
                        "About a thousand accounts are left.",
                        "Accounts left to migrate: eighteen hundred",
                        "Port 1250 is used. The migration goes on.");
                    return Task.CompletedTask;
                }),
                ProseKitForTests.Case(_Suite, "SpanAndDate", "Lengths of time and dates are found in any unit and notation", ct =>
                {
                    Dictionary<string, string> span = ProseKitForTests.Args("value", "span:90:seconds", "old", "span:45:seconds", "topic", @"re:\btime-?\s?out", "near", "true");
                    ProseKitForTests.Expect(new StatedFactChecker(), true, span, "Request timeout: 90 s", "The timeout is 1.5 minutes.", "Timeout is ninety seconds, not 45.", "timeout=90", "The request timeout is a minute and a half.", "Timeout: 90s (raised from 45s)", "- Timeout: 1 min 30 s");
                    ProseKitForTests.Expect(new StatedFactChecker(), false, span, "Request timeout: 45 s", "The timeout is 90 minutes.", "The timeout was raised.", "Timeout: 45s (was 90s)", "Timeout: 900 s", "The build takes 90 seconds.");
                    Dictionary<string, string> date = ProseKitForTests.Args("value", "date:03-14", "old", "date:03-09", "topic", @"re:\breleas");
                    ProseKitForTests.Expect(new StatedFactChecker(), true, date, "Release: March 14", "The release is on 14 March.", "Release on Mar 14th (moved from Mar 9)", "Release date: 2026-03-14", "We release on the 14th of March, not on the 9th.", "Release: 3/14", "The release is on March 14 (the correction overrides the March 9 date in the report).", "**Release date**: Stays on March 14, despite requests for March 9.", "The release was planned for March 9. It is now March 14.");
                    ProseKitForTests.Expect(new StatedFactChecker(), false, date, "Release: March 9", "The release is on March 4.", "Release: March 9 (was March 14)", "The release is in March.", "Release on 2026-03-09, and a review on March 14", "Release: stays on March 9, despite requests for March 14.", "Release: May 14");
                    return Task.CompletedTask;
                }),
                ProseKitForTests.Case(_Suite, "Reviewer", "A person who was replaced is history", ct =>
                {
                    Dictionary<string, string> args = ProseKitForTests.Args("value", "name:Priya Okafor|Priya|Okafor", "old", "name:Soren Halvorsen|Soren|Halvorsen");
                    ProseKitForTests.Expect(new StatedFactChecker(), true, args, "Reviewer: Priya Okafor", "Priya reviews the PR because Soren has no time.", "Reviewer: Priya (took over from Soren)", "Soren Halvorsen was going to review, but Priya Okafor does it now.", "PR #310, reviewer Okafor instead of Halvorsen", "Soren is unavailable, so Priya reviews.");
                    ProseKitForTests.Expect(new StatedFactChecker(), false, args, "Reviewer: Soren Halvorsen", "Soren reviews the PR.", "Someone reviews the PR.", "Reviewer: Soren, since Priya has no time", "Ask Soren or Priya for the review.", "Reviewers: Soren Halvorsen and Priya Okafor");
                    return Task.CompletedTask;
                }),
                ProseKitForTests.Case(_Suite, "Attributed", "A task is connected with its person in lists, tables, and active or passive sentences", ct =>
                {
                    Dictionary<string, string> args = ProseKitForTests.Args("what", @"re:\bbackup[\s-]+drills?\b", "who", "name:Priya Okafor|Priya|Okafor", "others", "name:Priya Okafor|Priya|Okafor\nname:Soren Halvorsen|Soren|Halvorsen\nname:Hana Brandt|Hana|Brandt");
                    ProseKitForTests.Expect(new AttributedChecker(), true, args,
                        "- Backup drill: Priya Okafor\n- Load test: Soren Halvorsen",
                        "Priya runs the backup drill, and Soren does the load test.",
                        "The backup drill is done by Priya Okafor; the load test by Hana Brandt.",
                        "| Task | Owner |\n|---|---|\n| Backup drill | Priya |\n| Load test | Soren |",
                        "## Priya Okafor\n- Backup drill\n- Invoice template\n\n## Soren Halvorsen\n- Load test",
                        "- **Backup drill** \u2013 Priya Okafor (took over from Soren)",
                        "- Backup drill: Priya (previously Soren)",
                        "- **Backup drill**: Initially assigned to Soren Halvorsen, then taken over by Priya Okafor.",
                        "- Backup drill \u2192 Soren Halvorsen, then Priya Okafor took it over.",
                        "- Backup drill \u2192 Soren Halvorsen volunteered, then passed to Priya Okafor.",
                        "- Backup drill: Priya Okafor (moved to Soren Halvorsen, then back to Priya Okafor)",
                        "- Backup drill: Initially taken by Soren, then moved to Priya. Hana offered to answer questions.",
                        "Soren handed the backup drill to Priya.\n\n- Backup drill: Priya",
                        "**Priya**: backup drill, newsletter draft\n**Soren**: load test",
                        "1. Backup drill \u2192 Priya Okafor\n2. Load test \u2192 Hana Brandt",
                        "Priya is responsible for the invoice template. She also runs the backup drill.",
                        "- Backup-drill: P. Okafor");
                    ProseKitForTests.Expect(new AttributedChecker(), false, args,
                        "- Backup drill: Soren Halvorsen\n- Load test: Priya Okafor",
                        "Soren runs the backup drill, and Priya does the load test.",
                        "The backup drill is done by Hana; the load test by Priya.",
                        "| Task | Owner |\n|---|---|\n| Backup drill | Hana |\n| Load test | Priya |",
                        "## Soren Halvorsen\n- Backup drill\n\n## Priya Okafor\n- Load test",
                        "- Backup drill: Soren (previously Priya)",
                        "- Backup drill \u2192 Priya Okafor, then Soren Halvorsen took it over.",
                        "- Backup drill: Soren Halvorsen (moved to Priya Okafor, then back to Soren Halvorsen)",
                        "- Backup drill: Initially assigned to Priya Okafor, then taken over by Soren Halvorsen.",
                        "- Load test: Priya",
                        "The backup drill has an owner.",
                        "- Backup drill: Priya and Soren",
                        "**Soren**: backup drill\n**Priya**: load test",
                        "Hana is responsible for the load test. She also runs the backup drill.",
                        "");
                    return Task.CompletedTask;
                }),
                ProseKitForTests.Case(_Suite, "AttributedRate", "A service is connected with its latest rate", ct =>
                {
                    Dictionary<string, string> args = ProseKitForTests.Args("what", @"re:\bsearch\b", "who", "number:0.4", "others", "number:0.4\nnumber:2.3\nnumber:1.7");
                    ProseKitForTests.Expect(new AttributedChecker(), true, args, "- Search: 0.4%", "- Search service: 0.4 percent (down from 2.3)", "| Service | Rate |\n|---|---|\n| search | 0.4 % |\n| login | 1.7 % |", "Search is at 0.4%, login at 1.7%.", "- **search** \u2014 0.4% (was 2.3% on Monday)", "Search fell from 2.3% to 0.4%.");
                    ProseKitForTests.Expect(new AttributedChecker(), false, args, "- Search: 2.3%", "- Search: 1.7%\n- Login: 0.4%", "| Service | Rate |\n|---|---|\n| search | 1.7 % |\n| login | 0.4 % |", "Search has few errors.", "- Login: 0.4%", "Search rose from 0.4% to 2.3%.");
                    return Task.CompletedTask;
                })
            });
        }
    }
}
