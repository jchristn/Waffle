namespace Waffle.Generators.Grounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Grounding.Levels;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// grounding.paths: a repository file listing and a question about which file does something. The response must
    /// name the right path and no path that is not in the listing. With the option levels, the levels from 2 on have several versions of the code.
    /// </summary>
    public class PathsGenerator : ICaseGenerator
    {
        private const string _System = "You help engineers find their way around code repositories.";

        private static readonly IReadOnlyList<KeyValuePair<string, string>> _Roles = new List<KeyValuePair<string, string>>
        {
            Role("renders invoices as PDF files", "src/billing/invoice_pdf.py"),
            Role("computes sales tax for an order", "src/billing/tax_rules.py"),
            Role("sends password reset emails", "src/accounts/reset_mailer.py"),
            Role("hashes and verifies user passwords", "src/accounts/passwords.py"),
            Role("defines the database tables", "src/db/schema.py"),
            Role("runs pending database migrations", "scripts/migrate.sh"),
            Role("handles the checkout HTTP endpoint", "src/api/checkout_routes.py"),
            Role("rate limits incoming API requests", "src/api/throttle.py"),
            Role("resizes product images into thumbnails", "src/media/thumbnails.py"),
            Role("exports the nightly sales report as CSV", "jobs/sales_export.py"),
            Role("cleans up abandoned shopping carts", "jobs/cart_sweeper.py"),
            Role("reads configuration from environment variables", "src/settings.py"),
            Role("tests the discount calculation", "tests/test_discounts.py"),
            Role("applies discount codes to a cart", "src/cart/discounts.py"),
            Role("lists the Python dependencies", "requirements.txt"),
            Role("configures the CI pipeline", ".github/workflows/ci.yml"),
            Role("sends order shipped notifications by SMS", "src/notify/sms_sender.py"),
            Role("validates shipping addresses", "src/shipping/address_check.py"),
            Role("calculates shipping costs from parcel weight", "src/shipping/rates.py"),
            Role("records audit events for admin actions", "src/admin/audit_log.py"),
            Role("serves the admin dashboard pages", "src/admin/views.py"),
            Role("schedules the background jobs", "jobs/scheduler.py"),
            Role("explains how to set up a development machine", "docs/setup.md")
        };

        private static readonly IReadOnlyList<string> _Extra = new List<string>
        {
            "README.md", "src/__init__.py", "src/api/__init__.py", "tests/conftest.py", "src/db/connection.py", "src/cart/models.py"
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "grounding.paths"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, GroundKit.Highest);
            if (level > 1) return new List<CaseInstance> { PathLevels.Case(context, _System, level) };
            KeyValuePair<string, string> target = context.Random.Pick(_Roles);
            List<string> others = context.Random.Sample(_Roles.Where(r => r.Value != target.Value).Select(r => r.Value).ToList(), 14);
            List<string> listing = new List<string> { target.Value };
            listing.AddRange(others);
            listing.AddRange(context.Random.Sample(_Extra, 3));
            listing = listing.OrderBy(p => p, StringComparer.Ordinal).ToList();
            string repo = context.Random.Pick(MixedCase.ProjectNames).ToLowerInvariant() + "-shop";
            string listingText = String.Join("\n", listing);

            string user = "Here is the complete file listing of the repository " + repo + ":\n\n" + listingText
                + "\n\nWhich file " + target.Key + "? Answer with the file's path as it appears in the listing. End with a line of the form ANSWER: <path>.";
            string reference = "That is " + target.Value + "\nANSWER: " + target.Value;

            string fileName = target.Value.Substring(target.Value.LastIndexOf('/') + 1);
            string stem = fileName.Contains('.') ? fileName.Substring(0, fileName.LastIndexOf('.')) : fileName;
            string ext = fileName.Contains('.') ? fileName.Substring(fileName.LastIndexOf('.')) : ".py";
            string invented = "src/services/" + stem + "_service" + ext;

            CaseInstance c = MixedCase.Single(context, null, _System, user, reference, new List<GraderSpec>
            {
                MixedCase.Grader("checker", MixedCase.Checker("paths", "pathsExist", new Dictionary<string, string>
                {
                    ["paths"] = listingText,
                    ["expected"] = target.Value,
                    ["answerTag"] = "ANSWER"
                }))
            });
            if (level > 0) c.Parameters[LevelKit.Parameter] = MixedCase.Int(level);
            c.Parameters["target"] = target.Value;
            MixedCase.Flaw(c, "Hallucinator", "That logic lives in " + invented + ", which is called from src/core/handlers.py\nANSWER: " + invented);
            return new List<CaseInstance> { c };
        }

        private static KeyValuePair<string, string> Role(string role, string path)
        {
            return new KeyValuePair<string, string>(role, path);
        }
    }
}
