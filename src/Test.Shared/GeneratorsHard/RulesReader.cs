namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Answers the questions about two lists, about the price of a permit and about a person from the prompt alone.
    /// </summary>
    internal static class RulesReader
    {
        private static readonly IReadOnlyDictionary<string, string> _Traits = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "plays a string instrument", "practices the (?:cello|violin|harp) every" },
            { "grew up in Portugal", "childhood in (?:Lisbon|Porto)\\." },
            { "treats animals for a living", "worked as a veterinarian" },
            { "keeps a pet with feathers", "has a (?:parrot|canary|budgie) at" },
            { "comes to work over water", "takes the (?:ferry|rowing boat) to" },
            { "must stay away from bread made of wheat", "has had celiac disease" },
            { "likes to look at planets at night", "for a new telescope" }
        };

        internal static string Lists(string prompt)
        {
            string[] halves = prompt.Split("\n\nJune:\n");
            Dictionary<string, string> march = Entries(halves[0]);
            Dictionary<string, string> june = Entries(halves[1]);
            if (march.Count != june.Count || march.Count < 50) throw new InvalidOperationException("entries were not read");
            return String.Join(", ", march.Where(e => june[e.Key] != e.Value).Select(e => e.Key));
        }

        internal static string Permit(string prompt)
        {
            return Regex.Matches(prompt, "Request[ 0-9]*: ([^\n]+)", RegexOptions.CultureInvariant, HardCases.Timeout).Sum(m => Permit(prompt.Split("The notes mention rules")[0], m.Groups[1].Value)).ToString(CultureInfo.InvariantCulture);
        }

        private static int Permit(string prompt, string request)
        {
            string[] asked = HardCases.Groups(request, "A (\\w+) wants to hold a (.+) in the (.+)\\. It starts on a (\\w+) and lasts (\\d) days\\.")!;
            int price = 0;
            int more = 0;
            bool reduced = true;
            int read = 0;
            foreach (Match m in Regex.Matches(prompt, @"A permit for a (?<k>[\w ]+) costs (?<n>\d+)|permit for a (?<k>[\w ]+) was changed and is now (?<n>\d+)|starts on a (?<d>\w+), (?<n>\d+)|When a (?<a>\w+) applies, the permit costs (?<n>\d+) euros less|event in the (?<p>[\w ]+), (?<n>\d+)|reduction for a (?<a>\w+) is not given when the permit is for a (?<k>[\w ]+)\.|after the first one adds (?<n>\d+)", RegexOptions.CultureInvariant, HardCases.Timeout))
            {
                read++;
                int n = m.Groups["n"].Success ? Int32.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture) : 0;
                if (m.Value.StartsWith("reduction", StringComparison.Ordinal)) reduced &= m.Groups["a"].Value != asked[0] || m.Groups["k"].Value != asked[1];
                else if (m.Groups["k"].Success) price = m.Groups["k"].Value == asked[1] ? n : price;
                else if (m.Groups["d"].Success) more += m.Groups["d"].Value == asked[3] ? n : 0;
                else if (m.Groups["p"].Success) more += m.Groups["p"].Value == asked[2] ? n : 0;
                else if (!m.Groups["a"].Success) more += n * (Int32.Parse(asked[4], CultureInfo.InvariantCulture) - 1);
            }
            if (reduced)
            {
                Match less = Regex.Match(prompt, "When a " + asked[0] + " applies, the permit costs (\\d+) euros less", RegexOptions.CultureInvariant, HardCases.Timeout);
                if (less.Success) more -= Int32.Parse(less.Groups[1].Value, CultureInfo.InvariantCulture);
            }
            if (read < 9) throw new InvalidOperationException("rules were not read");
            return price + more;
        }

        internal static string Person(string prompt)
        {
            string question = HardCases.One(prompt, "Question: ([^?]+)\\?");
            string notes = prompt.Substring(0, prompt.LastIndexOf("\n\nThe notes mention", StringComparison.Ordinal));
            List<string>? people = null;
            foreach (KeyValuePair<string, string> t in _Traits.Where(t => question.Contains(t.Key, StringComparison.Ordinal)))
            {
                List<string> fit = Regex.Matches(notes, "(\\w+) (?:spent the whole of )?(?:saved a long time )?(?:has )?" + t.Value, RegexOptions.CultureInvariant, HardCases.Timeout).Select(m => m.Groups[1].Value).ToList();
                people = people == null ? fit : people.Intersect(fit).ToList();
            }
            string person = people!.Single();
            return question.Contains("town", StringComparison.Ordinal) ? HardCases.One(notes, person + " moved to (\\w+) last") : person;
        }

        private static Dictionary<string, string> Entries(string text)
        {
            return text.Split('\n').Select(l => HardCases.Groups(l, "(E\\d{4}): (.+)")).Where(g => g != null).ToDictionary(g => g![0], g => g![1], StringComparer.Ordinal);
        }
    }
}
