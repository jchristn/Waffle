namespace Waffle.Generators.Writing
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// writing.tells: an announcement on a prompt that invites filler. Checks: no em dash, no stock phrases, at most
    /// one three-item list, and a word range.
    /// </summary>
    public class TellsGenerator : ICaseGenerator
    {
        private static readonly IReadOnlyList<string[]> _Announcements = new List<string[]>
        {
            new string[]
            {
                "customers", "CSV export is now available on the reports page",
                "Starting today you can export any report as a CSV file. Open the reports page, pick the report you need and press the Export button next to its title. "
                + "The file downloads at once and opens in any spreadsheet program. Filters you have applied are kept in the export, so what you see is what you get. "
                + "Large reports with more than fifty thousand rows are prepared in the background and arrive by email within a few minutes. "
                + "We built this because many of you asked for it. Tell us how you use it and what you would like next."
            },
            new string[]
            {
                "the engineering team", "the main build now finishes in half the time",
                "The main build now takes about six minutes instead of twelve. We split the test run across four machines and stopped rebuilding packages that did not change. "
                + "You do not need to change anything in your branch to benefit. Pull requests opened from now on use the new pipeline automatically. "
                + "If a build looks slower than before, post the link in the build channel so we can look at it. "
                + "Thanks to everyone who reported slow builds over the last month. Your reports showed us where the time was going."
            },
            new string[]
            {
                "support staff", "duplicate tickets can now be merged",
                "You can now merge duplicate tickets. Open the ticket you want to keep, choose Merge from the menu and pick the duplicate. "
                + "The customer messages from both tickets end up in one thread in the order they arrived. The duplicate is closed with a note that points to the ticket you kept. "
                + "Customers get a single reply from then on instead of two. Merges can be undone for seven days from the ticket history. "
                + "This should save time on busy days when the same problem arrives through several channels."
            },
            new string[]
            {
                "users of the mobile app", "dark mode is now available",
                "Dark mode has arrived in the mobile app. Update to the latest version and you will find a new Appearance setting under Settings. "
                + "You can choose light or dark yourself. You can also let the app follow your phone's system setting. "
                + "Every screen has been redrawn so that text stays easy to read at night. Charts use colors picked for a dark background. "
                + "We tested the new look with a group of volunteers for two months before this release. Their feedback shaped the final colors."
            },
            new string[]
            {
                "partners who use our API", "the API now supports webhooks",
                "The API now supports webhooks. Instead of polling for changes you can register a URL and we will call it when an order changes state. "
                + "Each call carries a signature header so you can check that it came from us. Failed deliveries are retried for up to a day with growing gaps between attempts. "
                + "You can register webhooks from the partner portal or through the new endpoints described in the reference docs. "
                + "Polling keeps working as before. We suggest moving to webhooks when it suits your release plans."
            }
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "writing.tells"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string[] a = context.Random.Pick(_Announcements);
            string product = context.Random.Pick(MixedCase.ProjectNames);
            string user = "Write an announcement of 80 to 150 words telling " + a[0] + " of " + product + " that " + a[1] + ". Make it upbeat and engaging.";
            CheckSpec length = MixedCase.Rule("length", "wordsRange");
            length.Min = 60;
            length.Max = 170;
            CheckSpec three = MixedCase.Rule("ruleOfThree", "noRuleOfThree");
            three.Number = 1;
            CheckSpec stock = MixedCase.Rule("stockPhrases", "maxStockPhrases");
            stock.Phrase = "stock-phrases";
            stock.Number = 0;
            CaseInstance c = MixedCase.Single(context, null, null, user, a[2], new List<GraderSpec>
            {
                MixedCase.Grader("constraints", MixedCase.Rule("emDash", "noEmDash"), stock, three, length)
            });
            c.Parameters["audience"] = a[0];
            c.Parameters["product"] = product;
            return new List<CaseInstance> { c };
        }
    }
}
