namespace Waffle.Journaling
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using Waffle.Reporting;

    /// <summary>
    /// Journal entries as single lines of JSON. Thread safe.
    /// </summary>
    public static class RunJournalJson
    {
        /// <summary>
        /// Write an entry as one line without a line break.
        /// </summary>
        /// <param name="entry">Entry. Not null.</param>
        /// <returns>JSON.</returns>
        public static string Serialize(RunJournalEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            return JsonSerializer.Serialize(entry, RunJournalJsonContext.Default.RunJournalEntry);
        }

        /// <summary>
        /// Read one line.
        /// </summary>
        /// <param name="line">JSON. Not null.</param>
        /// <returns>Entry.</returns>
        /// <exception cref="JsonException">The line is not a journal entry.</exception>
        public static RunJournalEntry Deserialize(string line)
        {
            ArgumentNullException.ThrowIfNull(line);
            return JsonSerializer.Deserialize(line, RunJournalJsonContext.Default.RunJournalEntry) ?? throw new JsonException("The entry is null.");
        }

        /// <summary>
        /// A copy of an entry without the given secret values.
        /// </summary>
        /// <param name="entry">Entry. Not null.</param>
        /// <param name="secrets">Secret values. Not null.</param>
        /// <returns>The entry itself when there are no secrets, otherwise a copy.</returns>
        public static RunJournalEntry Scrub(RunJournalEntry entry, IReadOnlyCollection<string?> secrets)
        {
            ArgumentNullException.ThrowIfNull(entry);
            ArgumentNullException.ThrowIfNull(secrets);
            return secrets.Count < 1 ? entry : Deserialize(ReportRedactor.ScrubJson(Serialize(entry), secrets));
        }
    }
}
