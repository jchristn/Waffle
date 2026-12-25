namespace Waffle.Reporting
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// A list of sentences that remembers which of them have a code. Not thread safe, like the list it is.
    /// </summary>
    internal sealed class MessageLog : List<string>
    {
        internal List<ReportMessage> Messages { get; } = new List<ReportMessage>();

        // Callers pass lists of their own to public methods. Those get the sentence only.
        internal static void Add(List<string> list, ReportMessage message)
        {
            ArgumentNullException.ThrowIfNull(list);
            ArgumentNullException.ThrowIfNull(message);
            list.Add(message.Text);
            if (list is MessageLog log) log.Messages.Add(message);
        }

        internal void Take(List<string> other)
        {
            ArgumentNullException.ThrowIfNull(other);
            AddRange(other);
            if (other is MessageLog log) Messages.AddRange(log.Messages);
        }

        // Codes of the sentences that a report or plan holds, each once, or null when none has one.
        internal static List<ReportMessage>? For(IEnumerable<string?> texts, IEnumerable<ReportMessage> messages)
        {
            ArgumentNullException.ThrowIfNull(texts);
            ArgumentNullException.ThrowIfNull(messages);
            HashSet<string?> held = new HashSet<string?>(texts, StringComparer.Ordinal);
            List<ReportMessage> ret = messages.Where(m => held.Remove(m.Text)).ToList();
            return ret.Count < 1 ? null : ret;
        }
    }
}
