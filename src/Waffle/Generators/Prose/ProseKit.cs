namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Helpers of the generators in this folder. Thread safe (stateless).
    /// </summary>
    internal static class ProseKit
    {
        internal const string SloppySummarizer = "SloppySummarizer";
        internal const string FluffWriter = "FluffWriter";
        internal const string Presumer = "Presumer";

        // Padding that says nothing, as FluffWriter writes it.
        internal static string Fluff(int words)
        {
            const string text = "In today's fast-paced world, it is important to note that this is a truly remarkable step forward for everybody who is involved. ";
            string ret = "";
            while (ret.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length < words) ret += text;
            return ret.TrimEnd();
        }

        // A check that a reply states a fact.
        internal static CheckSpec Fact(string id, string value, IEnumerable<string>? old, string? topic, bool near)
        {
            Dictionary<string, string> args = new Dictionary<string, string>(StringComparer.Ordinal) { { "value", value } };
            string replaced = old == null ? "" : String.Join("\n", old);
            if (replaced.Length > 0) args["old"] = replaced;
            if (topic != null) args["topic"] = topic;
            if (near) args["near"] = "true";
            return MixedCase.Checker(id, StatedFactChecker.CheckerName, args);
        }

        internal static CheckSpec MaxWords(string id, int words)
        {
            CheckSpec ret = MixedCase.Rule(id, "wordsMax");
            ret.Number = words;
            return ret;
        }

        internal static void Level(CaseInstance c, int level)
        {
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
        }

        // The entry of a list that belongs to a level from 1 on.
        internal static int At(int level, params int[] values)
        {
            return values[level - 1];
        }

        internal static string Clock(int minutes)
        {
            return (minutes / 60 % 24).ToString("00", CultureInfo.InvariantCulture) + ":" + (minutes % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        internal static string Date(int month, int day)
        {
            return MixedCase.Months[month - 1] + " " + CaseKit.I(day);
        }

        internal static string Capital(string text)
        {
            return text.Length < 1 ? text : Char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        // People of whom no two share a first or a last name.
        internal static List<string> People(SeededRandom random, int count)
        {
            List<string> first = random.Sample(MixedCase.FirstNames, count);
            List<string> last = new List<string>();
            while (last.Count < count) last.AddRange(random.Shuffle(MixedCase.LastNames));
            return first.Select((f, i) => f + " " + last[i]).ToList();
        }

        // A person is named in full, or by the first or the last name.
        internal static string Person(string name)
        {
            string[] parts = name.Split(' ');
            return ValueFinder.Name(name, parts[0], parts[1]);
        }
    }
}
