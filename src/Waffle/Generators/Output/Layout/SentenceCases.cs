namespace Waffle.Generators.Output.Layout
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// output.length.words from level 2: a text with one sentence on each line, where each sentence has an exact number of
    /// words that depends on its place, and at higher levels a given word, a given first letter and words to avoid.
    /// </summary>
    internal static class SentenceCases
    {
        private static readonly string[] _Topics = new string[] { "a day at a small harbor", "how a village market works", "a week in a repair shop", "what happens in a library before it opens", "a long train journey", "how a garden changes over a year" };
        private static readonly string[] _Words = new string[] { "copper", "morning", "ladder", "window", "silence", "engine", "paper", "bridge", "winter", "basket", "rope", "letters", "bread", "clock", "rain", "shoes" };
        private static readonly string[] _Spelled = new string[] { "STREAM", "PLANET", "BRIDGE", "WINTER", "GARDEN", "MARKET", "HARBOR", "SPRING" };
        private static readonly string[] _Longer = new string[] { "MOUNTAIN", "BUILDING", "SANDWICH", "TREASURE", "HOSPITAL", "MERCHANT" };
        private static readonly string[] _Starters = new string[] { "Actors", "Bakers", "Clerks", "Drivers", "Editors", "Farmers", "Guards", "Helpers", "Inspectors", "Jugglers", "Keepers", "Librarians", "Miners", "Nurses", "Owners", "Painters", "Quarrymen", "Runners", "Sailors", "Teachers", "Ushers", "Vendors", "Workers" };
        private static readonly string[] _Tails = new string[] { "before lunch", "without any hurry", "in small groups", "on busy days", "near every gate", "after long shifts", "during most weeks", "with great care", "under bright lamps", "behind closed doors", "for no extra pay", "until late evening" };

        internal static CaseInstance Make(GeneratorContext context, int level)
        {
            SeededRandom r = context.Random;
            string topic = r.Pick(_Topics);
            string spelled = level == 4 ? r.Pick(_Spelled) : level == 5 ? r.Pick(_Longer) : "";
            int count = level == 2 ? 4 : level == 3 ? 5 : spelled.Length;
            int odd = r.Range(7, 12);
            int even = odd + r.Range(2, 5);
            int special = r.Range(2, count - 1);
            int few = r.Range(4, 5);
            List<int> sizes = Enumerable.Range(1, count).Select(i => level > 2 && i == special ? few : level == 2 ? odd + i - 1 : i % 2 == 1 ? odd : even).ToList();
            List<string> wanted = Enumerable.Repeat("", count).ToList();
            List<int> places = level < 3 ? new List<int>() : r.Sample(Enumerable.Range(0, count).ToList(), level - 1);
            List<string> words = r.Sample(_Words, places.Count);
            for (int i = 0; i < places.Count; i++) wanted[places[i]] = words[i];

            StringBuilder p = new StringBuilder("Write about ").Append(topic).Append(" in exactly ").Append(count).Append(" sentences. Put each sentence on a line of its own. Words are what spaces separate, so \"well-known\" is one word.\n\n");
            if (level == 2) p.Append("- The first sentence has exactly ").Append(odd).Append(" words. Each sentence after it has exactly one word more than the one before.\n");
            else p.Append("- Sentences 1, 3, 5 and so on have exactly ").Append(odd).Append(" words, and sentences 2, 4, 6 and so on exactly ").Append(even).Append(". The one exception is sentence ").Append(special).Append(", which has exactly ").Append(few).Append(" words.\n");
            for (int i = 0; i < count; i++) if (wanted[i].Length > 0) p.Append("- Sentence ").Append(i + 1).Append(" contains the word \"").Append(wanted[i]).Append("\".\n");
            if (spelled.Length > 0) p.Append("- The first letters of the sentences, read from top to bottom, spell ").Append(spelled).Append(".\n");
            if (level > 4) p.Append("- The words \"the\", \"a\" and \"and\" do not occur.\n");
            p.Append("\nReply with these lines only: no title, no numbers, no list marks.");

            List<string> sentences = new List<string>();
            for (int i = 0; i < count; i++) sentences.Add(Sentence(r, spelled.Length > 0 ? spelled[i] : (char)0, wanted[i], sizes[i]));
            string reference = String.Join("\n", sentences);
            Dictionary<string, string> args = new Dictionary<string, string>(StringComparer.Ordinal) { { "words", String.Join(",", sizes) } };
            if (places.Count > 0) args["contains"] = String.Join(",", wanted);
            if (spelled.Length > 0) args["starts"] = spelled;
            if (level > 4) args["avoid"] = "the,a,and";
            CaseInstance c = CaseKit.Single(context, null, null, p.ToString(), reference);
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            c.Parameters["sentences"] = CaseKit.I(count);
            CaseKit.Grader(c, "checker", CaseKit.Checker("text", SentencePlanChecker.CheckerName, args));
            CaseKit.Flaw(CaseKit.Turn(c), OutputFlaws.Model, "Sure " + OutputFlaws.EmDash + " here" + OutputFlaws.Apostrophe + "s the text:\n\n" + String.Join(" ", sentences) + " The end" + OutputFlaws.Ellipsis);
            return c;
        }

        private static string Sentence(SeededRandom r, char letter, string word, int size)
        {
            List<string> made = new List<string> { letter == 0 ? r.Pick(_Starters) : r.Pick(_Starters.Where(s => s[0] == letter).ToList()), "mention", word.Length > 0 ? word : r.Pick(new string[] { "work", "weather", "music", "money" }) };
            foreach (string tail in r.Shuffle(_Tails))
            {
                string[] more = tail.Split(' ');
                if (made.Count + more.Length <= size) made.AddRange(more);
            }
            string[] fill = new string[] { "today", "again" };
            for (int i = 0; made.Count < size; i++) made.Add(fill[i]);
            return String.Join(" ", made) + ".";
        }
    }
}
