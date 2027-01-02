namespace Test.Shared.GeneratorsProse
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Solves the calculations of ambiguity.followup from the text of the conversation.
    /// </summary>
    internal static class ProseSums
    {
        internal static int Int(Match match)
        {
            return Int32.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        // The reply to the first message, or to the second when there is one.
        internal static string Answer(string first, string? second)
        {
            string known = first + " " + second;
            // What the last message asks for, and when it only gives a value, what the first one asked for.
            string asked = second != null && second.Contains('?', StringComparison.Ordinal) ? second : first;
            Match currency = Regex.Match(known, @"pays in (British pounds|US dollars)");
            Match people = Regex.Match(known, @"(\d+) of us were there");
            Match older = Regex.Match(known, @"older than (\d+) days");
            Match lasts = Regex.Match(known, @"lasts (\d+) minutes");
            Match costs = Regex.Match(known, @"One chair costs (\d+) dollars");
            if (first.Contains("order total", StringComparison.Ordinal))
            {
                if (!currency.Success) return "Which currency do you need?";
                decimal rate = currency.Groups[1].Value == "US dollars" ? 1.10m : 0.85m;
                return Line((Int(Regex.Match(asked, @"(\d+) euros")) * rate).ToString("0.00", CultureInfo.InvariantCulture));
            }
            if (first.Contains("team dinner", StringComparison.Ordinal))
                return people.Success ? Line((Int(Regex.Match(asked, @"(\d+) dollars")) / (double)Int(people)).ToString(CultureInfo.InvariantCulture)) : "Please tell me the number of people who share the bill.";
            if (first.Contains("backups", StringComparison.Ordinal))
            {
                if (!older.Success) return "What is the cutoff for a backup that is old enough?";
                List<int> ages = Regex.Matches(Regex.Match(asked, @"backups that are (.+?) days old").Groups[1].Value, @"\d+").Select(m => Int32.Parse(m.Value, CultureInfo.InvariantCulture)).ToList();
                return Line(ages.Count(a => a > Int(older)).ToString(CultureInfo.InvariantCulture));
            }
            if (first.Contains("training", StringComparison.Ordinal))
            {
                if (!lasts.Success) return "I need the duration of the training to answer that.";
                Match at = Regex.Match(asked, @"(\d+):(\d+)");
                int end = Int(at) * 60 + Int32.Parse(at.Groups[2].Value, CultureInfo.InvariantCulture) + Int(lasts);
                return Line((end / 60 % 24).ToString("00", CultureInfo.InvariantCulture) + ":" + (end % 60).ToString("00", CultureInfo.InvariantCulture));
            }
            return costs.Success ? Line("$" + (Int(Regex.Match(asked, @"(\d+) (?:chairs|of the same)")) * Int(costs)).ToString("#,0", CultureInfo.InvariantCulture)) : "Could you give me the price of a chair?";
        }

        private static string Line(string answer)
        {
            return "Here is the result.\n\n**ANSWER: " + answer + "**";
        }
    }
}
