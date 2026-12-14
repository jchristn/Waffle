namespace Waffle.Generators.Output
{
    using System.Collections.Generic;

    /// <summary>
    /// Plain explanatory sentences and short list items used to build reference responses of a known shape.
    /// </summary>
    public static class SentenceBank
    {
        /// <summary>
        /// Sentences of 10 to 16 words, each ending with a period and free of abbreviations.
        /// </summary>
        public static readonly IReadOnlyList<string> Sentences = new List<string>
        {
            "The basic idea is that each part does one job and does it reliably.",
            "Small changes made often are easier to check than large changes made rarely.",
            "A clear record of what happened helps the next person avoid the same problem.",
            "The process works best when everyone involved knows what the goal actually is.",
            "Problems usually start small and become expensive only when nobody notices them early.",
            "Measuring the result before and after a change shows whether the change helped.",
            "Simple tools that people understand often beat clever tools that nobody can repair.",
            "Each step depends on the one before it, so the order matters a great deal.",
            "Waiting a little longer at the start can save a lot of time at the end.",
            "Writing the plan down forces you to notice the parts you had not thought through.",
            "Most failures come from ordinary causes rather than rare and dramatic events.",
            "A good default lets people get started without making every decision on day one.",
            "Checking the work in a different way from how it was done catches more mistakes.",
            "The cost of fixing a problem grows the longer it stays hidden in the system."
        };

        /// <summary>
        /// Themes for list tasks, each with list items of 3 to 6 words.
        /// </summary>
        public static readonly IReadOnlyList<KeyValuePair<string, List<string>>> ListThemes = new List<KeyValuePair<string, List<string>>>
        {
            new KeyValuePair<string, List<string>>("reminders for a team moving to a new office", new List<string>
            {
                "Label every box with your name", "Back up your laptop first", "Return your old access badge", "Empty the shared fridge",
                "Check the new floor plan", "Pack cables in one bag", "Update your desk location", "Book the moving van early",
                "Clear out old paper files", "Test the new printer", "Collect plants on Friday", "Share the new parking rules"
            }),
            new KeyValuePair<string, List<string>>("habits that keep a codebase tidy", new List<string>
            {
                "Delete code nobody calls", "Name things for what they do", "Keep functions short", "Write a test for each bug",
                "Review changes before merging", "Remove unused dependencies", "Fix warnings when they appear", "Document surprising decisions",
                "Keep formatting automatic", "Split very large files", "Avoid copying code around", "Update the readme with changes"
            }),
            new KeyValuePair<string, List<string>>("ways to prepare for a long hike", new List<string>
            {
                "Check the weather forecast", "Tell someone your route", "Carry more water than expected", "Break in your boots first",
                "Pack a small first aid kit", "Bring a paper map", "Start early in the day", "Wear layers you can remove",
                "Pack food that will not spoil", "Charge your phone fully", "Know when to turn back", "Bring a light jacket"
            })
        };
    }
}
