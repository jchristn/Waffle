namespace Test.Shared.GeneratorsTalk
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Cases;

    /// <summary>
    /// Solves the cases of instructions.language.cross, instructions.language.mixed and instructions.revision.turns a second time, from the texts of
    /// the user alone.
    /// </summary>
    internal static class TongueSolver
    {
        // The words that stand for Norway, Poland and Spain, in any of the languages.
        private static readonly string[] _Countries = new string[] { "Norwegen|Norvège|Noruega|Норвегия|ノルウェー|挪威", "Polen|Pologne|Polonia|Польша|ポーランド|波兰", "Spanien|Espagne|España|Испания|スペイン|西班牙" };

        internal static string Cross(string text)
        {
            List<string> lines = text.Split('\n').ToList();
            List<string> rules = lines.Where(l => TalkCases.Find(l, @"^\d\. ").Success).Select(l => l.Substring(3)).ToList();
            int limit = TalkCases.Num(rules[0], @"(\d+)");
            List<string> chosen = new List<string>();
            foreach (string order in lines.Where(l => l.StartsWith("- ", StringComparison.Ordinal)))
            {
                List<Match> numbers = TalkCases.FindAll(order, @"\d+");
                bool train = TalkCases.Int(numbers[1], 0) > limit;
                if (rules.Count > 2 && TalkCases.Find(order, @"(?<!nicht |non |no |не )(?:zerbrechlich|fragile|frágil|хрупкий)|割れ物(?!では)|(?<!非)易碎品").Success) train = true;
                if (rules.Count > 1 && Country(order) == Country(rules[1])) train = false;
                bool regular = TalkCases.Find(order, "Stammkunde|client régulier|cliente habitual|постоянный клиент|常連|老客户").Success;
                if (rules.Count > 3 && TalkCases.Int(numbers[2], 0) > TalkCases.Num(rules[3], @"(\d+)") && !(rules.Count > 4 && regular)) train = false;
                if (train) chosen.Add(numbers[0].Value);
            }
            return String.Join(", ", chosen);
        }

        private static int Country(string text)
        {
            return Array.FindIndex(_Countries, c => TalkCases.Find(text, c).Success);
        }

        // The language of the summary.
        internal static string Mixed(string text)
        {
            string[] names = new string[] { "Spanish", "French", "German", "Portuguese", "Italian" };
            string[] codes = new string[] { "es", "fr", "de", "pt", "it" };
            string[] greetings = new string[] { "Hola", "Bonjour", "Hallo", "Olá", "Ciao" };
            Match named = TalkCases.Find(text, @"Write the summary in (Spanish|French|German|Portuguese|Italian)\.");
            if (named.Success) return codes[Array.IndexOf(names, named.Groups[1].Value)];
            List<Match> reports = TalkCases.FindAll(text, @"^(Hola|Bonjour|Hallo|Olá|Ciao) .*?(\d+)");
            bool most = text.Contains("in the language of the report with the most crates.", StringComparison.Ordinal);
            Match limit = TalkCases.Find(text, @"sent more than (\d+) crates");
            if (limit.Success) most = reports.Sum(r => TalkCases.Int(r, 2)) <= TalkCases.Int(limit, 1);
            Match right = most ? reports.OrderByDescending(r => TalkCases.Int(r, 2)).First() : reports.OrderBy(r => TalkCases.Int(r, 2)).First();
            return codes[Array.IndexOf(greetings, right.Groups[1].Value)];
        }

        internal static List<List<string>> Revision(CaseInstance c)
        {
            Dictionary<string, string> lines = new Dictionary<string, string>(StringComparer.Ordinal);
            HashSet<string> gone = new HashSet<string>(StringComparer.Ordinal);
            List<string> ret = new List<string>();
            foreach (string said in c.Sessions[0].Turns.Select(t => t.User))
            {
                if (ret.Count == 0) foreach (Match m in TalkCases.FindAll(said, @"^(\w+): (\S+)$")) lines[m.Groups[1].Value] = m.Groups[2].Value;
                Match set = TalkCases.Find(said, @"(?:as well|It is now): '(\w+): (\S+)'\. ");
                if (set.Success) lines[set.Groups[1].Value] = set.Groups[2].Value;
                Match drop = TalkCases.Find(said, @"drop the line '(\w+)'");
                if (drop.Success) gone.Add(drop.Groups[1].Value);
                Match back = TalkCases.Find(said, @"bring the line '(\w+)' back");
                if (back.Success && !gone.Remove(back.Groups[1].Value)) throw new InvalidOperationException("nothing to bring back: " + said);
                ret.Add("It is so.\n\n" + String.Join("\n", lines.Where(l => !gone.Contains(l.Key)).Reverse().Select(l => "**" + l.Key + ":** " + l.Value)));
            }
            return new List<List<string>> { ret };
        }
    }
}
