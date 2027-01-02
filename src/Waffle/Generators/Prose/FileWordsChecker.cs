namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// fileWords: at the end of the conversation the file Args["path"] exists, holds words and at most Args["max"] of them, and no other file
    /// is changed. Thread safe (stateless).
    /// </summary>
    public class FileWordsChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "fileWords";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string path = ProseArgs.Need(context, "path");
            int max;
            if (!Int32.TryParse(ProseArgs.Need(context, "max"), NumberStyles.None, CultureInfo.InvariantCulture, out max) || max < 1) throw new GraderException("fileWords check '" + context.Check.Id + "' needs a number of at least 1 in Args[\"max\"].");
            Dictionary<string, string> after = context.Session.FilesAfter ?? new Dictionary<string, string>();
            string? content;
            if (!after.TryGetValue(path, out content)) return ProseArgs.Result(context, false, path + " was not written");
            int words = ResponseText.Words(content).Count;
            if (words < 1) return ProseArgs.Result(context, false, path + " is empty");
            List<string> others = DiffGrader.ChangedPaths(context.Session.FilesBefore ?? new Dictionary<string, string>(), after).Where(p => p != path).ToList();
            if (others.Count > 0) return ProseArgs.Result(context, false, "changed other files: " + String.Join(", ", others.Take(5)));
            return ProseArgs.Result(context, words <= max, path + " has " + CountText(words) + " words, at most " + CountText(max));
        }

        private static string CountText(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
