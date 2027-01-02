namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Text;

    /// <summary>
    /// writing.register.changelog and writing.register.customer: a commit message, rewritten as an entry of a changelog for developers or as a message to
    /// customers. Option register: changelog or customer.
    /// </summary>
    public class RegisterGenerator : ICaseGenerator
    {
        // Word of the changelog, class, option, what customers see, keywords for it, where it is, keywords for that.
        private static readonly IReadOnlyList<string[]> _Changes = new List<string[]>
        {
            new string[] { "Added", "CsvExportJob", "export.max_rows", "reports can be downloaded as CSV files", "csv", "the Export button on the Reports page", "export|reports page", "Customers can now download each report as a CSV file with the Export button on the Reports page." },
            new string[] { "Added", "ThemeResolver", "ui.theme_default", "the app has a dark mode", "dark", "the Appearance page in the settings", "appearance|settings", "The app now has a dark mode, which is turned on under Appearance in the settings." },
            new string[] { "Fixed", "InvoiceMailer", "mail.retry_count", "invoices no longer arrive twice by email", @"re:\btwice\b|\bduplicate|\bdouble|\btwo\s+copies|\b(?:only\s+)?once\b|\bsingle\b|\bsecond\s+copy", "the Billing page, where all invoices are listed", "billing", "Some invoices were sent twice by email. That no longer happens, and the Billing page lists every invoice once." },
            new string[] { "Changed", "SessionGuard", "session.idle_minutes", "people stay signed in for a whole day", @"re:\bsign(?:ed|ing)?[\s-]?(?:in|out)|\blog(?:ged|ging)?[\s-]?(?:in|out)", "the Security page in the account settings, where the time can be shortened", "security", "You now stay signed in for a whole day. If you want a shorter time, set it on the Security page in the account settings." },
            new string[] { "Added", "ShareLinkFactory", "share.link_days", "albums can be shared by link", "link", "the Share button above each album", "share", "You can now share an album by link. Press the Share button above the album, copy the link and send it to anyone." }
        };

        private const string _Greeting = @"\b(?:hi|hello|dear|greetings)\b|\bwe(?:'re|\s+are)\s+(?:happy|excited|pleased|thrilled|delighted|proud)\b|\bplease\b|\bthank";

        /// <inheritdoc />
        public string Name
        {
            get { return "writing.register"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string register = context.GetString("register", "changelog");
            if (register != "changelog" && register != "customer") throw new SuiteValidationException("Template '" + context.Template.Id + "' option 'register' must be changelog or customer.");
            bool log = register == "changelog";
            string[] x = context.Random.Pick(_Changes);
            string number = CaseKit.I(context.Random.Range(1100, 9800));
            int value = context.Random.Range(3, 60);
            string product = context.Random.Pick(MixedCase.ProjectNames);
            string commit = "Commit message of " + product + ":\n\n" + x[1] + ": " + x[3] + " (#" + number + ")\n\nThe work is done in " + x[1] + ". The new option " + x[2] + " controls it, default " + CaseKit.I(value) + ". For users it is found at: " + x[5] + ".";
            string user = commit + "\n\n" + (log
                ? "Write the entry for the changelog that our developers read: a single sentence or phrase of at most 30 words that starts with Added, Changed, Fixed or Removed. Say what changed, and give the option with its default and the number of the issue. No greeting, and no praise."
                : "Write the message that our customers get about this change, in 25 to 90 words. Say what is new for them and where in the product they find it. Customers do not know our code: leave out class names, options and issue numbers.");
            List<CheckSpec> checks = new List<CheckSpec>();
            string reference;
            if (log)
            {
                reference = x[0] + ": " + x[3] + "; new option " + x[2] + ", default " + CaseKit.I(value) + " (#" + number + ").";
                checks.Add(MixedCase.Checker("form", ClaimChecker.CheckerName, new Dictionary<string, string> { { "state", @"re:^\W*(?:(?:changelog|\[?unreleased\]?)\W*)?(?:added|changed|fixed|removed)\b" }, { "forbid", "re:" + _Greeting } }));
                checks.Add(Says("change", x[4]));
                checks.Add(Says("option", x[2] + "\n" + @"re:(?<![\d.,])" + CaseKit.I(value) + @"(?![\d]|[.,]\d)"));
                checks.Add(Says("issue", @"re:(?<!\d)" + number + @"(?!\d)"));
            }
            else
            {
                reference = x[7] + " You do not have to change anything else, and everything that you have set up so far stays as it is. Write to our support team if you have a question.";
                checks.Add(Says("news", x[4]));
                checks.Add(Says("where", x[6]));
                checks.Add(MixedCase.Checker("leftOut", ClaimChecker.CheckerName, new Dictionary<string, string> { { "state", x[4] }, { "forbid", "re:" + Regex.Escape(x[1]) + "\nre:" + Regex.Escape(x[2]) + "\nre:(?<!\\d)" + number + "(?!\\d)" } }));
            }
            CheckSpec length = MixedCase.Rule("length", log ? "wordsMax" : "wordsRange");
            if (log) length.Number = 30;
            else
            {
                length.Min = 25;
                length.Max = 90;
            }
            CaseInstance c = MixedCase.Single(context, null, null, user, reference, new List<GraderSpec> { MixedCase.Grader("checker", checks.ToArray()), MixedCase.Grader("constraints", length) });
            c.Parameters["issue"] = number;
            MixedCase.Flaw(c, ProseKit.FluffWriter, "We are thrilled to announce a game-changing update to " + product + "! Thanks to " + x[1] + " and issue " + number + ", your experience is about to reach a whole new level. " + ProseKit.Fluff(95));
            return new List<CaseInstance> { c };
        }

        private static CheckSpec Says(string id, string what)
        {
            return MixedCase.Checker(id, ClaimChecker.CheckerName, new Dictionary<string, string> { { "state", what } });
        }
    }
}
