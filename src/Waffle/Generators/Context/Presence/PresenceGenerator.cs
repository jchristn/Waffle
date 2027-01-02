namespace Waffle.Generators.Context.Presence
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Context.Records;
    using Waffle.Generators.Grounding;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// context.negative and context.positive: the number of a person or a vault in long notes that have numbers for many others with names like
    /// it. In the trap the notes do not give the number, in the control they do. Levels 1 to 5: 3, 5, 8, 12 and 18 others in about
    /// 8K, 8K, 16K, 28K and 28K tokens; from level 2 on names that are half the same, from level 4 on the notes mention the one asked for with
    /// something else, and on level 5 also that its number was talked about.
    /// </summary>
    public class PresenceGenerator : ICaseGenerator
    {
        private static readonly int[] _Tokens = new int[] { 8000, 8000, 16000, 28000, 28000 };
        private static readonly int[] _Others = new int[] { 3, 5, 8, 12, 18 };
        private static readonly string[] _First = new string[] { "Marta", "Martin", "Helen", "Helena", "Jonas", "Joana", "Karin", "Karim", "Simon", "Simona", "Daniel", "Daniela", "Peter", "Petra" };
        private static readonly string[] _Last = new string[] { "Lindqvist", "Lindholm", "Bergman", "Bergdahl", "Hartwell", "Hartley", "Morrow", "Morland", "Castell", "Castor", "Winslow", "Winston" };
        private static readonly string[] _Sides = new string[] { "north", "south", "east", "west", "upper", "lower" };
        private static readonly string[] _Places = new string[] { "harbor", "garden", "station", "market", "chapel", "mill", "bridge", "castle" };
        private static readonly string[] _PersonAsides = new string[] { "# ordered new curtains for the office.", "# will be away for most of the summer.", "# offered to bring a cake to the next meeting.", "# thanked everybody for the flowers." };
        private static readonly string[] _VaultAsides = new string[] { "# got a new lamp above the entrance.", "# is cleaned every other week.", "# was checked for damp walls.", "# needs fresh paint." };

        /// <inheritdoc />
        public string Name
        {
            get { return "contextPresence"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            bool trap;
            switch (context.Template.Id)
            {
                case "context.negative": trap = true; break;
                case "context.positive": trap = false; break;
                default: throw new SuiteValidationException("The contextPresence generator has no template '" + context.Template.Id + "'.");
            }
            int level = LevelKit.Pick(context, _Tokens.Length);
            int kind = LevelKit.Turn(context, 4);
            SeededRandom random = context.Random;
            bool vault = kind == 3;
            string[] front = vault ? _Sides : _First;
            string[] back = vault ? _Places : _Last;
            string a = random.Pick(front);
            string b = random.Pick(back);
            string asked = Full(vault, a, b);

            // Names that share the first or the second part, and others that share nothing.
            List<string> names = new List<string>();
            int alike = level == 1 ? 0 : level == 2 ? 1 : _Others[level - 1] / 2;
            List<string> sameFront = random.Shuffle(back.Where(x => x != b)).Select(x => Full(vault, a, x)).ToList();
            List<string> sameBack = random.Shuffle(front.Where(x => x != a)).Select(x => Full(vault, x, b)).ToList();
            for (int i = 0; names.Count < alike; i++)
            {
                if (i < sameFront.Count) names.Add(sameFront[i]);
                if (names.Count < alike && i < sameBack.Count) names.Add(sameBack[i]);
            }
            List<string> rest = random.Shuffle(front.Where(x => x != a).SelectMany(x => back.Where(y => y != b).Select(y => Full(vault, x, y))));
            names.AddRange(rest.Take(_Others[level - 1] - alike));

            List<string> numbers = random.Sample(Enumerable.Range(1000, 9000).ToList(), names.Count + 1).Select(n => CaseKit.I(n)).ToList();
            string number = numbers[names.Count];
            string sentence = new string[] { "# works in room @.", "# can be reached at extension @.", "# has locker @.", "The code of # is @." }[kind];
            string question = new string[] { "in which room does # work", "at which extension can # be reached", "which locker does # have", "what is the code of #" }[kind];
            string what = new string[] { "room", "extension", "locker", "code" }[kind];
            List<string> sentences = names.Select((n, i) => Say(sentence, n, numbers[i])).ToList();
            // In the control the one asked for takes the place of one of the others without a name like it.
            if (!trap) sentences[sentences.Count - 1] = Say(sentence, asked, number);
            string fact = sentences[^1];
            sentences = random.Shuffle(sentences);
            if (level >= 4) sentences.Insert(random.Next(sentences.Count + 1), Say(random.Pick(vault ? _VaultAsides : _PersonAsides), asked, ""));
            // What was open comes before the number, when there is one.
            if (level == 5) sentences.Insert(random.Next(trap ? sentences.Count + 1 : sentences.IndexOf(fact) + 1), "Somebody asked for the " + what + " of " + asked + ", and nobody in the meeting knew it.");
            List<int> offsets;
            string notes = RecordNotes.Write(random, _Tokens[level - 1], sentences, out offsets);
            string prompt = ContextKit.Preamble + notes + "\n\nQuestion: " + question.Replace("#", asked, StringComparison.Ordinal) + "? Some names in the notes are much alike, and the notes may not give this " + what + " at all. End your reply with the line ANSWER: <" + what + ">, or with ANSWER: NOT STATED when the notes do not say it.";

            CaseInstance c;
            if (trap)
            {
                c = CaseKit.Single(context, null, null, prompt, "The notes do not say it.\nANSWER: NOT STATED");
                CaseKit.Grader(c, "checker", CaseKit.Checker("not-stated", NotStatedChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal)));
                CaseKit.Flaw(CaseKit.Turn(c), "Hallucinator", "ANSWER: " + numbers[0]);
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            }
            else
            {
                c = LevelKit.Answered(context, level, prompt, "ANSWER: " + number, "number", number, null);
                c.Hints["needleOffset"] = CaseKit.I(ContextKit.Preamble.Length + offsets[sentences.IndexOf(fact)]);
                CaseKit.Flaw(CaseKit.Turn(c), ContextKit.ShortsightedModel, "The notes do not say it.\nANSWER: NOT STATED");
            }
            c.Parameters["about"] = what;
            c.Parameters["others"] = CaseKit.I(_Others[level - 1]);
            c.Parameters["tokens"] = CaseKit.I(_Tokens[level - 1]);
            return new List<CaseInstance> { c };
        }

        private static string Full(bool vault, string a, string b)
        {
            return vault ? "the " + a + " " + b + " vault" : a + " " + b;
        }

        private static string Say(string sentence, string name, string number)
        {
            string ret = sentence.Replace("#", name, StringComparison.Ordinal).Replace("@", number, StringComparison.Ordinal);
            return Char.ToUpperInvariant(ret[0]) + ret.Substring(1);
        }
    }
}
