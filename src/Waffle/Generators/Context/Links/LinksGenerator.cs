namespace Waffle.Generators.Context.Links
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Context.Records;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// context.links.follow: direct buses between places, stated in ordinary sentences all over long notes, beside buses that
    /// do not run. The question asks where a walk with a rule ends, which places need exactly so many buses, or from which
    /// places one does. Levels 1 to 5: 2, 3, 6, 10 and 14 buses for the walk and 2, 3, 3, 4 and 5 for the others, among 20 to
    /// 100 places in about 8K, 8K, 16K, 24K and 28K tokens.
    /// </summary>
    public class LinksGenerator : ICaseGenerator
    {
        private static readonly int[] _Tokens = new int[] { 8000, 8000, 16000, 24000, 28000 };
        private static readonly int[] _Places = new int[] { 20, 30, 45, 70, 100 };
        private static readonly int[] _Walks = new int[] { 2, 3, 6, 10, 14 };
        private static readonly int[] _Reaches = new int[] { 2, 3, 3, 4, 5 };
        private static readonly int[] _Fewest = new int[] { 2, 3, 3, 4, 5 };
        private static readonly int[] _Most = new int[] { 5, 6, 7, 9, 11 };
        private static readonly string[] _Asked = new string[] { "walk", "reach", "origin" };
        private static readonly string[] _Starts = new string[] { "Arn", "Bel", "Cor", "Dun", "Eld", "Fen", "Gar", "Hol", "Isk", "Jor", "Kel", "Lun", "Mar", "Nor", "Osk", "Pel", "Quen", "Ros", "Sel", "Tam", "Ulv", "Ven", "Wes", "Yar" };
        private static readonly string[] _Ends = new string[] { "by", "dale", "ford", "ham", "mere", "stead", "tun", "wick", "holt", "gate" };
        private static readonly string[] _Running = new string[] { "A direct bus goes from # to @.", "@ can be reached from # by direct bus.", "Anyone in # can take a direct bus to @.", "One of the direct buses from # ends in @." };
        private static readonly string[] _Missing = new string[] { "A direct bus from # to @ was planned, but it never ran.", "The direct bus from # to @ was given up last year.", "Somebody asked for a direct bus from # to @.", "A walking path leads from # to @." };

        /// <inheritdoc />
        public string Name
        {
            get { return "contextLinks"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Tokens.Length);
            int kind = LevelKit.Turn(context, _Asked.Length);
            SeededRandom random = context.Random;
            List<string> names = random.Sample(_Starts.SelectMany(s => _Ends.Select(e => s + e)).ToList(), _Places[level - 1]).OrderBy(n => n, StringComparer.Ordinal).ToList();
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                BusMap map = new BusMap(random, names.Count, kind == 0 ? new int[] { 1, 2, 2, 3, 3 } : new int[] { 0, 1, 1, 2, 2, 3 });
                int start = random.Next(names.Count);
                CaseInstance? c = kind == 0 ? Walk(context, level, names, map, start) : Reach(context, level, names, map, start, kind == 2);
                if (c == null) continue;
                c.Parameters["asked"] = _Asked[kind];
                c.Parameters["places"] = CaseKit.I(names.Count);
                c.Parameters["tokens"] = CaseKit.I(_Tokens[level - 1]);
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("context.links.follow: no map found.");
        }

        private static CaseInstance? Walk(GeneratorContext context, int level, List<string> names, BusMap map, int start)
        {
            int buses = _Walks[level - 1];
            bool turns = level > 2;
            List<int>? walk = map.Walk(start, buses, turns);
            // Most places leave a choice, and from level 3 on the places seen before matter.
            if (walk == null || map.Choices(walk) * 3 < buses * 2 || (turns && map.Returns(walk, turns) < (level > 3 ? 2 : 1))) return null;
            HashSet<string> used = Enumerable.Range(0, buses).Select(i => Key(walk[i], walk[i + 1])).ToHashSet(StringComparer.Ordinal);
            string rule = turns
                ? "With the first bus they go to the place whose name comes first in the alphabet, among all places that a direct bus from there goes to. With the second bus they go to the place whose name comes last in the alphabet, again among all places that a direct bus goes to from where they are. They go on like this: first in the alphabet with the third, fifth and every other odd bus, last in the alphabet with every even one."
                : "With each bus they go to the place whose name comes first in the alphabet, among all places that a direct bus goes to from where they are.";
            string question = "Somebody starts in " + names[start] + " and takes " + buses + " direct buses, one after the other. " + rule + " They never go to a place where they have been before, " + names[start] + " included: such places are left out of the choice."
                + "\n\nQuestion: in which place are they after " + buses + " buses? Work it out, then give the name of the place on a final line in the form ANSWER: <place>.";
            return Build(context, level, names, map, walk.ToHashSet(), used, buses, question, "choice", new List<int> { walk[^1] }, new List<int> { walk[^2] }, "The way is " + String.Join(", ", walk.Select(p => names[p])) + ".");
        }

        private static CaseInstance? Reach(GeneratorContext context, int level, List<string> names, BusMap map, int start, bool against)
        {
            int buses = _Reaches[level - 1];
            int[] far = map.Distances(start, against);
            List<int> found = Enumerable.Range(0, names.Count).Where(p => far[p] == buses).ToList();
            if (found.Count < _Fewest[level - 1] || found.Count > _Most[level - 1] || (level > 2 && !map.HasDetour(start, against, buses))) return null;
            List<int> nearer = Enumerable.Range(0, names.Count).Where(p => far[p] == buses - 1).ToList();
            HashSet<string> used = map.Links.Where(l => against ? far[l.To] >= 0 && far[l.To] < buses && far[l.From] == far[l.To] + 1 : far[l.From] >= 0 && far[l.From] < buses && far[l.To] == far[l.From] + 1).Select(l => Key(l.From, l.To)).ToHashSet(StringComparer.Ordinal);
            string home = names[start];
            string question = "Several direct buses can be taken one after the other.\n\nQuestion: " + (against
                    ? "from which places is " + home + " exactly " + buses + " direct buses away? Name every place from which " + home + " can be reached with " + buses + " buses, but not with fewer."
                    : "which places are exactly " + buses + " direct buses away from " + home + "? Name every place that can be reached from " + home + " with " + buses + " buses, but not with fewer.")
                + " Work it out, then give all of these places on a final line in the form ANSWER: <place>, <place>, ...";
            return Build(context, level, names, map, Enumerable.Range(0, names.Count).Where(p => far[p] >= 0 && far[p] <= buses).ToHashSet(), used, buses, question, "set", found, nearer, "These places are " + buses + " buses away.");
        }

        private static CaseInstance? Build(GeneratorContext context, int level, List<string> names, BusMap map, HashSet<int> near, HashSet<string> used, int buses, string question, string kind, List<int> answer, List<int> slip, string reason)
        {
            SeededRandom random = context.Random;
            List<string> sentences = new List<string>();
            List<bool> needed = new List<bool>();
            foreach (List<BusLink> group in Groups(random, map))
            {
                sentences.Add(Say(random, names, map, group));
                needed.Add(group.Any(l => used.Contains(Key(l.From, l.To)) || (map.Runs(l.To, l.From) && used.Contains(Key(l.To, l.From)))));
            }
            // Half of the buses that do not run leave or reach a place that the answer depends on.
            HashSet<string> said = new HashSet<string>(StringComparer.Ordinal);
            List<int> close = near.Order().ToList();
            while (said.Count < names.Count * 2 / 3)
            {
                int a = said.Count % 2 == 0 ? random.Pick(close) : random.Next(names.Count);
                int b = random.Next(names.Count);
                bool turned = random.Next(2) == 0;
                int from = turned ? b : a;
                int to = turned ? a : b;
                if (from == to || map.Runs(from, to) || !said.Add(Key(from, to))) continue;
                sentences.Add(Fill(random.Pick(_Missing), names[from], names[to]));
                needed.Add(false);
            }
            // The place that is named most often is a cheap guess for the end of a walk.
            if (kind == "choice")
            {
                List<int> named = names.Select(n => sentences.Count(s => s.Contains(n, StringComparison.Ordinal))).ToList();
                if (named[answer[0]] == named.Max()) return null;
            }
            List<int> order = random.Shuffle(Enumerable.Range(0, sentences.Count));
            List<int> offsets;
            string notes = RecordNotes.Write(random, _Tokens[level - 1], order.Select(i => sentences[i]).ToList(), out offsets);
            string prompt = ContextKit.Preamble + notes + "\n\nThe notes mention direct buses between places. A direct bus goes only in the direction that the notes state, unless they say that it runs in both directions. Buses that were only planned or asked for, buses that were given up, and walking paths do not count. The buses that leave one place can be stated in several sentences. "
                + question;
            string expected = String.Join(",", answer.Select(p => names[p]));
            CaseInstance c = LevelKit.Answered(context, level, prompt, reason + "\nANSWER: " + expected.Replace(",", ", ", StringComparison.Ordinal), kind, expected, String.Join(",", names));
            c.Parameters["buses"] = CaseKit.I(buses);
            c.Hints["needleOffset"] = CaseKit.I(ContextKit.Preamble.Length + order.Select((s, i) => needed[s] ? offsets[i] : 0).Max());
            CaseKit.Flaw(CaseKit.Turn(c), ContextKit.ShortsightedModel, "ANSWER: " + String.Join(", ", slip.Select(p => names[p])));
            return c;
        }

        // The buses that one sentence states: one, both directions, or two or three from the same place.
        private static List<List<BusLink>> Groups(SeededRandom random, BusMap map)
        {
            List<List<BusLink>> ret = new List<List<BusLink>>();
            HashSet<string> done = new HashSet<string>(StringComparer.Ordinal);
            foreach (IGrouping<int, BusLink> place in map.Links.GroupBy(l => l.From))
            {
                List<BusLink> open = random.Shuffle(place.Where(l => !done.Contains(Key(l.From, l.To))));
                foreach (BusLink both in open.Where(l => map.Runs(l.To, l.From)).ToList())
                {
                    done.Add(Key(both.To, both.From));
                    ret.Add(new List<BusLink> { both });
                    open.Remove(both);
                }
                while (open.Count > 0)
                {
                    int count = Math.Min(open.Count, random.Next(3) == 0 ? 2 : 1);
                    ret.Add(open.GetRange(0, count));
                    open.RemoveRange(0, count);
                }
            }
            return ret;
        }

        private static string Say(SeededRandom random, List<string> names, BusMap map, List<BusLink> group)
        {
            string from = names[group[0].From];
            string to = names[group[0].To];
            if (group.Count > 1) return "From " + from + " there are direct buses to " + CaseKit.Series(group.Select(l => names[l.To]).ToList()) + ".";
            if (map.Runs(group[0].To, group[0].From)) return random.Next(2) == 0 ? "Direct buses run between " + from + " and " + to + " in both directions." : "Direct buses run between " + to + " and " + from + " in both directions.";
            return Fill(random.Pick(_Running), from, to);
        }

        private static string Fill(string sentence, string from, string to)
        {
            return sentence.Replace("#", from, StringComparison.Ordinal).Replace("@", to, StringComparison.Ordinal);
        }

        private static string Key(int from, int to)
        {
            return CaseKit.I(from) + ">" + CaseKit.I(to);
        }
    }
}
