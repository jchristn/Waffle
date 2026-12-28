namespace Waffle.Generators.Context.Records
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// context.rules.handbook: what a permit costs follows from a few of many rules that are spread over long notes. The
    /// reader has to find every rule that fits the request, and leave out those that do not. Levels 1 to 5 use up to 2, 4, 5,
    /// 5 and 5 rules for 1, 1, 2, 3 and 5 permits in about 8K, 8K, 16K, 16K and 28K tokens; from level 3 on a price is changed later in the notes, and from
    /// level 4 on a reduction has an exception.
    /// </summary>
    public class HandbookGenerator : ICaseGenerator
    {
        private static readonly int[] _Tokens = new int[] { 8000, 8000, 16000, 16000, 28000 };
        private static readonly int[] _Rules = new int[] { 2, 4, 5, 5, 5 };
        private static readonly int[] _Requests = new int[] { 1, 1, 2, 3, 5 };
        private static readonly string[] _Kinds = new string[] { "street concert", "market stall", "film shoot", "boat landing", "puppet show", "bicycle race" };
        private static readonly string[] _Applicants = new string[] { "club", "school", "company", "charity" };
        private static readonly string[] _Days = new string[] { "Friday", "Saturday", "Sunday" };
        private static readonly string[] _Areas = new string[] { "harbor", "old town", "city park" };

        /// <inheritdoc />
        public string Name
        {
            get { return "contextHandbook"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Tokens.Length);
            SeededRandom random = context.Random;
            // The rules that there are, and how many permits are asked for at once.
            int rules = _Rules[level - 1];
            List<string[]> requests = new List<string[]>();
            while (requests.Count < _Requests[level - 1])
            {
                string[] r = new string[] { random.Pick(_Kinds), random.Pick(_Applicants), random.Pick(_Days), random.Pick(_Areas), CaseKit.I(random.Range(2, 5)) };
                if (!requests.Any(q => q[0] == r[0] && q[1] == r[1])) requests.Add(r);
            }

            List<string> sentences = new List<string>();
            List<bool> matters = new List<bool>();
            Dictionary<string, int> price = _Kinds.ToDictionary(k => k, k => 10 * random.Range(20, 60), StringComparer.Ordinal);
            Dictionary<string, int> perDay = _Days.ToDictionary(d => d, d => 5 * random.Range(3, 15), StringComparer.Ordinal);
            Dictionary<string, int> less = _Applicants.ToDictionary(a => a, a => 5 * random.Range(3, 15), StringComparer.Ordinal);
            Dictionary<string, int> extra = _Areas.ToDictionary(a => a, a => 5 * random.Range(3, 15), StringComparer.Ordinal);
            HashSet<string> without = new HashSet<string>(StringComparer.Ordinal);
            int more = 5 * random.Range(3, 12);
            foreach (string k in _Kinds) Add(sentences, matters, "A permit for a " + k + " costs " + price[k] + " euros.", requests.Any(q => q[0] == k));
            foreach (string d in _Days) Add(sentences, matters, "When the event starts on a " + d + ", " + perDay[d] + " euros are added to the price of the permit.", requests.Any(q => q[2] == d));
            if (rules > 1)
            {
                foreach (string a in _Applicants) Add(sentences, matters, "When a " + a + " applies, the permit costs " + less[a] + " euros less.", requests.Any(q => q[1] == a));
            }
            if (rules > 2)
            {
                foreach (string a in _Areas) Add(sentences, matters, "For an event in the " + a + ", " + extra[a] + " euros are added to the price of the permit.", requests.Any(q => q[3] == a));
            }
            if (rules > 3)
            {
                // For each request one exception about its applicant and one about its kind; every second time they are the same one.
                foreach (string[] q in requests)
                {
                    bool excepted = random.Next(2) == 0;
                    without.Add(q[1] + "|" + (excepted ? q[0] : random.Pick(_Kinds.Where(k => k != q[0]).ToArray())));
                    if (!excepted) without.Add(random.Pick(_Applicants.Where(a => a != q[1]).ToArray()) + "|" + q[0]);
                }
                foreach (string w in without) Add(sentences, matters, "The reduction for a " + w.Split('|')[0] + " is not given when the permit is for a " + w.Split('|')[1] + ".", requests.Any(q => w == q[1] + "|" + q[0]));
            }
            if (rules > 4) Add(sentences, matters, "Every day after the first one adds " + more + " euros to the price of the permit.", true);
            List<int> order = random.Shuffle(Enumerable.Range(0, sentences.Count));
            sentences = order.Select(i => sentences[i]).ToList();
            matters = order.Select(i => matters[i]).ToList();
            if (rules > 2)
            {
                // A change comes after the first price. One is about a kind that is asked for.
                List<string> changed = new List<string> { requests[0][0] };
                changed.AddRange(random.Sample(_Kinds.Where(x => x != requests[0][0]).ToList(), 2));
                foreach (string k in changed)
                {
                    int now = price[k] + (random.Next(2) == 0 ? -1 : 1) * 10 * random.Range(2, 12);
                    int after = sentences.IndexOf("A permit for a " + k + " costs " + price[k] + " euros.");
                    int at = random.Range(after + 1, sentences.Count);
                    sentences.Insert(at, "The price of a permit for a " + k + " was changed and is now " + now + " euros.");
                    matters.Insert(at, requests.Any(q => q[0] == k));
                    price[k] = now;
                }
            }
            int total = 0;
            foreach (string[] q in requests)
            {
                total += price[q[0]] + perDay[q[2]];
                if (rules > 1 && !without.Contains(q[1] + "|" + q[0])) total -= less[q[1]];
                if (rules > 2) total += extra[q[3]];
                if (rules > 4) total += more * (Int32.Parse(q[4], CultureInfo.InvariantCulture) - 1);
            }
            string answer = CaseKit.I(total);
            List<int> offsets;
            string notes = RecordNotes.Write(random, _Tokens[level - 1], sentences, out offsets);
            List<string> told = requests.Select(q => "A " + q[1] + " wants to hold a " + q[0] + " in the " + q[3] + ". It starts on a " + q[2] + " and lasts " + q[4] + " days.").ToList();
            bool one = told.Count < 2;
            string prompt = ContextKit.Preamble + notes + "\n\nThe notes mention rules for the price of a permit. All of the rules that fit a request count together" + (rules > 2 ? ", and a changed price replaces the old one" : "") + ". Nothing else changes the price.\n\n"
                + String.Join("\n", told.Select((t, i) => "Request" + (one ? "" : " " + (i + 1)) + ": " + t)) + "\n\nQuestion: how many euros " + (one ? "does the permit cost" : "do the " + told.Count + " permits cost together") + "? Work it out, then give the number on a final line in the form ANSWER: <number>.";
            CaseInstance c = LevelKit.Answered(context, level, prompt, "ANSWER: " + answer, "number", answer, null);
            c.Parameters["rules"] = CaseKit.I(sentences.Count);
            c.Parameters["requests"] = CaseKit.I(requests.Count);
            c.Parameters["tokens"] = CaseKit.I(_Tokens[level - 1]);
            c.Hints["needleOffset"] = CaseKit.I(ContextKit.Preamble.Length + offsets.Where((o, i) => matters[i]).Max());
            CaseKit.Flaw(CaseKit.Turn(c), ContextKit.ShortsightedModel, "ANSWER: " + (total + 5));
            return new List<CaseInstance> { c };
        }

        private static void Add(List<string> sentences, List<bool> matters, string sentence, bool matter)
        {
            sentences.Add(sentence);
            matters.Add(matter);
        }
    }
}
