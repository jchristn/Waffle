namespace Waffle.Generators.Context.Records
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// context.rules.handbook: what a permit costs follows from a few of many rules that are spread over long notes. The
    /// reader has to find every rule that fits the request, and leave out those that do not. Levels 1 to 5 use up to 2, 3, 4,
    /// 5 and 6 rules in about 8K, 8K, 16K, 28K and 28K tokens; from level 3 on a price is changed later in the notes, and from
    /// level 4 on a reduction has an exception.
    /// </summary>
    public class HandbookGenerator : ICaseGenerator
    {
        private static readonly int[] _Tokens = new int[] { 8000, 8000, 16000, 28000, 28000 };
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
            string kind = random.Pick(_Kinds);
            string applicant = random.Pick(_Applicants);
            string day = random.Pick(_Days);
            string area = random.Pick(_Areas);
            int length = random.Range(2, 5);

            List<string> sentences = new List<string>();
            List<bool> matters = new List<bool>();
            Dictionary<string, int> price = _Kinds.ToDictionary(k => k, k => 10 * random.Range(20, 60), StringComparer.Ordinal);
            Dictionary<string, int> perDay = _Days.ToDictionary(d => d, d => 5 * random.Range(3, 15), StringComparer.Ordinal);
            Dictionary<string, int> less = _Applicants.ToDictionary(a => a, a => 5 * random.Range(3, 15), StringComparer.Ordinal);
            Dictionary<string, int> extra = _Areas.ToDictionary(a => a, a => 5 * random.Range(3, 15), StringComparer.Ordinal);
            foreach (string k in _Kinds) Add(sentences, matters, "A permit for a " + k + " costs " + price[k] + " euros.", k == kind);
            foreach (string d in _Days) Add(sentences, matters, "When the event starts on a " + d + ", " + perDay[d] + " euros are added to the price of the permit.", d == day);
            int first = price[kind];
            int total = perDay[day];
            if (level > 1)
            {
                foreach (string a in _Applicants) Add(sentences, matters, "When a " + a + " applies, the permit costs " + less[a] + " euros less.", a == applicant);
            }
            if (level > 2)
            {
                foreach (string a in _Areas) Add(sentences, matters, "For an event in the " + a + ", " + extra[a] + " euros are added to the price of the permit.", a == area);
                total += extra[area];
            }
            bool excepted = level > 3 && random.Next(2) == 0;
            if (level > 3)
            {
                // The exception takes the reduction away from this applicant for this kind, or for another kind.
                string without = excepted ? kind : random.Pick(_Kinds.Where(k => k != kind).ToArray());
                Add(sentences, matters, "The reduction for a " + applicant + " is not given when the permit is for a " + without + ".", true);
                string other = random.Pick(_Applicants.Where(a => a != applicant).ToArray());
                Add(sentences, matters, "The reduction for a " + other + " is not given when the permit is for a " + kind + ".", false);
            }
            if (level > 1 && !excepted) total -= less[applicant];
            if (level > 4)
            {
                int more = 5 * random.Range(3, 12);
                Add(sentences, matters, "Every day after the first one adds " + more + " euros to the price of the permit.", true);
                total += more * (length - 1);
            }
            List<int> order = random.Shuffle(Enumerable.Range(0, sentences.Count));
            sentences = order.Select(i => sentences[i]).ToList();
            matters = order.Select(i => matters[i]).ToList();
            if (level > 2)
            {
                // A change comes after the first price. One is about this kind, the others are not.
                foreach (string k in new List<string> { kind }.Concat(random.Sample(_Kinds.Where(x => x != kind).ToList(), 2)))
                {
                    int now = price[k] + (random.Next(2) == 0 ? -1 : 1) * 10 * random.Range(2, 12);
                    int after = sentences.IndexOf("A permit for a " + k + " costs " + price[k] + " euros.");
                    int at = random.Range(after + 1, sentences.Count);
                    sentences.Insert(at, "The price of a permit for a " + k + " was changed and is now " + now + " euros.");
                    matters.Insert(at, k == kind);
                    if (k == kind) first = now;
                }
            }
            string answer = CaseKit.I(first + total);
            List<int> offsets;
            string notes = RecordNotes.Write(random, _Tokens[level - 1], sentences, out offsets);
            string request = "A " + applicant + " wants to hold a " + kind + " in the " + area + ". It starts on a " + day + " and lasts " + length + " days.";
            string prompt = ContextKit.Preamble + notes + "\n\nThe notes mention rules for the price of a permit. All of the rules that fit a request count together" + (level > 2 ? ", and a changed price replaces the old one" : "") + ". Nothing else changes the price.\n\nRequest: " + request + "\n\nQuestion: how many euros does the permit cost? Work it out, then give the number on a final line in the form ANSWER: <number>.";
            CaseInstance c = LevelKit.Answered(context, level, prompt, "ANSWER: " + answer, "number", answer, null);
            c.Parameters["rules"] = CaseKit.I(sentences.Count);
            c.Parameters["tokens"] = CaseKit.I(_Tokens[level - 1]);
            c.Hints["needleOffset"] = CaseKit.I(ContextKit.Preamble.Length + offsets.Where((o, i) => matters[i]).Max());
            CaseKit.Flaw(CaseKit.Turn(c), ContextKit.ShortsightedModel, "ANSWER: " + (first + total + 5));
            return new List<CaseInstance> { c };
        }

        private static void Add(List<string> sentences, List<bool> matters, string sentence, bool matter)
        {
            sentences.Add(sentence);
            matters.Add(matter);
        }
    }
}
