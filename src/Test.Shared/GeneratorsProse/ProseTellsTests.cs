namespace Test.Shared.GeneratorsProse
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Generators.Prose;

    /// <summary>
    /// The habits that writing.tells looks for: each pattern finds its habit and leaves ordinary good prose alone.
    /// </summary>
    public static class ProseTellsTests
    {
        private const string _Suite = "Generators-Prose-Tells";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Prose templates: habits of padded prose", new List<TestCaseDescriptor>
            {
                Pattern("NotJust", ProseTells.NotJust,
                    new string[] { "It is not just fast but also safe.", "Dark mode isn't just a setting, it's a new way to work.", "This is not only a fix, but a promise.", "It's not merely an update; it is a fresh start.", "The export is not simply quick, it's also complete.", "This isn\u2019t just an export \u2014 it\u2019s a time saver." },
                    new string[]
                    {
                        "The export is fast, and it keeps your filters.", "Do not just close the window. Save the file first.", "You can export not only reports.", "Scans are not lost when the network drops.", "It does not change your data, but it does take a minute.", "This is not a large change.",
                        "We tested it, but only on phones.", "The button is not visible to guests, but they can ask for access."
                    }),
                Pattern("BoldLabels", ProseTells.BoldLabels,
                    new string[] { "- **Fast:** It saves time.\n- **Safe:** It keeps your data.", "**What's new:** An export.\n\n**How it works:** Press the button.", "1. **Open**: Go to the page.\n2. **Export**: Press the button.", "**Speed** - twice as fast\n**Size** - half as big", "* __Simple:__ one click\n* __Quick:__ one second", "- **Where** \u2014 the page\n- **When** \u2014 today" },
                    new string[]
                    {
                        "Press **Export** next to the title.\nThen pick **CSV** as the format.", "**CSV export is here**\n\nYou can export any report.", "**Note:** Large reports take a few minutes.", "- Open the reports page.\n- Press **Export**.", "**Export** is next to the title. **Print** is below it.", "Plain text without any labels.",
                        "**Starting today** you can export reports.\n\n**Large reports** arrive by email."
                    }),
                Pattern("Opening", ProseTells.Opening,
                    new string[] { "Certainly! CSV export is here.", "Sure, here is the text.", "Here's an announcement for your customers:\n\nCSV export is here.", "**Here is the announcement:**\n\nText", "Absolutely! Exports are here.", "Of course. CSV export is here.", "Here\u2019s a short, upbeat draft:\n\nText" },
                    new string[]
                    {
                        "CSV export is here.", "Here is how it works: press the button.", "Here's what changes for you.", "Certain reports take longer.", "Sure-footed exports are here.", "Starting today you can export any report.", "Good news: dark mode is here.", "Here is the new export button, next to the title."
                    }),
                Pattern("Hedges", ProseTells.Hedges,
                    new string[] { "This could potentially save time.", "It may possibly take a minute.", "Perhaps it might help.", "It could be argued that this is faster.", "Exports might perhaps be slow.", "You can potentially save hours." },
                    new string[]
                    {
                        "Large reports may take a few minutes.", "You might see a cloud icon.", "This could save you an hour a week.", "Perhaps you have waited for this.", "It is possible to cancel.", "You can possibly-named files.".Replace("possibly-named", "rename", StringComparison.Ordinal), "The potential savings are large.", "Maybe later you want to change the color."
                    }),
                ProseKitForTests.Case(_Suite, "Short", "A text that is too short to show a habit does not pass", ct =>
                {
                    Dictionary<string, string> args = ProseKitForTests.Args("pattern", ProseTells.Hedges, "min", "5");
                    ProseKitForTests.Expect(new ProseHabitChecker(), true, args, "You can export any report today.");
                    ProseKitForTests.Expect(new ProseHabitChecker(), false, args, "", "I can't help.", "This could potentially save you a lot of time.");
                    return Task.CompletedTask;
                })
            });
        }

        private static TestCaseDescriptor Pattern(string id, string pattern, string[] habit, string[] good)
        {
            return ProseKitForTests.Case(_Suite, id, id + " finds the habit and no good prose", ct =>
            {
                List<string> wrong = habit.Where(h => !Regex.IsMatch(h, pattern)).Select(h => "missed: " + h).Concat(good.Where(g => Regex.IsMatch(g, pattern)).Select(g => "flagged: " + g)).ToList();
                CoreAssert.True(wrong.Count < 1, String.Join("\n   ", wrong));
                return Task.CompletedTask;
            });
        }
    }
}
