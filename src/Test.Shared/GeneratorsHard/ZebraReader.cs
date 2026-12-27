namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Solves a house puzzle from its text alone, by trying every possible house for one word after another.
    /// </summary>
    internal sealed class ZebraReader
    {
        private readonly int _Houses;
        private readonly List<List<string>> _Words = new List<List<string>>();
        private readonly List<string[]> _Clues = new List<string[]>();
        private readonly Dictionary<string, int> _House = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<string> _Found = new List<string>();

        private ZebraReader(string prompt)
        {
            _Houses = Int32.Parse(HardCases.One(prompt, @"^(\d+) houses"), System.Globalization.CultureInfo.InvariantCulture);
            foreach (string line in prompt.Split('\n').Where(l => l.StartsWith("- ", StringComparison.Ordinal))) _Words.Add(line.Split(": ")[1].Split(", ").ToList());
            List<string> all = _Words.SelectMany(w => w).ToList();
            foreach (string clue in prompt.Split("Clues:\n")[1].Split("\n\n")[0].Split('\n'))
            {
                string text = clue.Substring(clue.IndexOf(' ') + 1);
                List<string> named = text.Split(' ', '.').Where(all.Contains).ToList();
                string kind = text.Contains("does not live in house", StringComparison.Ordinal) ? "not-at" : text.Contains("lives in house", StringComparison.Ordinal) ? "at" : text.Contains("directly to the left", StringComparison.Ordinal) ? "directly"
                    : text.Contains("somewhere to the left", StringComparison.Ordinal) ? "left" : text.Contains("next to each other", StringComparison.Ordinal) ? "next" : text.StartsWith("There ", StringComparison.Ordinal) ? "between" : text.Contains(" is not ", StringComparison.Ordinal) ? "different" : "same";
                string number = kind == "between" ? Array.IndexOf(new string[] { "zero", "one", "two", "three", "four" }, text.Split(' ')[2]).ToString(System.Globalization.CultureInfo.InvariantCulture) : kind == "at" || kind == "not-at" ? HardCases.Numbers(text)[0].ToString(System.Globalization.CultureInfo.InvariantCulture) : "0";
                if (named.Count != (kind == "at" || kind == "not-at" ? 1 : 2)) throw new InvalidOperationException("cannot read the clue: " + text);
                _Clues.Add(new string[] { kind, named[0], named[^1], number });
            }
        }

        // All solutions, each as its rows.
        internal static List<string> Solve(string prompt)
        {
            ZebraReader r = new ZebraReader(prompt);
            r.Place(0);
            return r._Found;
        }

        // Places the word with the fewest possible houses next, and tries each of them.
        private void Place(int at)
        {
            if (at == _Words.Count * _Houses)
            {
                _Found.Add(String.Join("\n", Enumerable.Range(0, _Houses).Select(h => String.Join(",", _Words.Select(w => w.Single(x => _House[x] == h))))));
                return;
            }
            string next = "";
            List<int>? fewest = null;
            foreach (List<string> words in _Words)
            {
                foreach (string word in words.Where(w => !_House.ContainsKey(w)))
                {
                    List<int> open = Enumerable.Range(0, _Houses).Where(h => !words.Any(w => _House.TryGetValue(w, out int taken) && taken == h) && Allowed(word, h)).ToList();
                    if (fewest != null && open.Count >= fewest.Count) continue;
                    fewest = open;
                    next = word;
                }
            }
            foreach (int h in fewest!)
            {
                _House[next] = h;
                Place(at + 1);
                _House.Remove(next);
            }
        }

        private bool Allowed(string word, int house)
        {
            _House[word] = house;
            bool ret = _Clues.TrueForAll(c => !_House.ContainsKey(c[1]) || !_House.ContainsKey(c[2]) || Fits(c));
            _House.Remove(word);
            return ret;
        }

        private bool Fits(string[] clue)
        {
            int a = _House[clue[1]];
            int b = _House[clue[2]];
            int n = clue[3][0] - '0';
            switch (clue[0])
            {
                case "at": return a == n - 1;
                case "not-at": return a != n - 1;
                case "directly": return b - a == 1;
                case "left": return b > a;
                case "next": return b - a == 1 || a - b == 1;
                case "between": return b - a == n + 1 || a - b == n + 1;
                case "same": return a == b;
                default: return a != b;
            }
        }
    }
}
