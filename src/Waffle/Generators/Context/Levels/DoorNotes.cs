namespace Waffle.Generators.Context.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Context.Records;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The levels 2 to 5 of context.instruction.far: the rules at the start of long notes say how to write what the notes say about
    /// several doors.
    /// </summary>
    internal static class DoorNotes
    {
        // Doors that are asked for, other doors, and rules besides the code words.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 2, 1, 0 }, new int[] { 3, 2, 1 }, new int[] { 5, 3, 2 }, new int[] { 7, 4, 3 } };
        private static readonly string[] _Colors = new string[] { "red", "blue", "green", "yellow", "white", "brown", "gray", "orange" };
        private static readonly string[] _Words = new string[] { "tulip", "anchor", "candle", "pebble", "violin", "ladder", "walnut", "saddle", "feather", "bucket", "lantern", "marble" };

        internal static CaseInstance Case(GeneratorContext context, int level, int tokens, string word)
        {
            SeededRandom random = context.Random;
            int[] size = _Sizes[level - 2];
            string[] words = random.Sample(_Words, _Colors.Length).ToArray();
            string[] colors = random.Shuffle(_Colors).ToArray();
            List<string> places = ContextKit.Places(random, size[0] + size[1]);
            List<string> first = new List<string>();
            List<string> later = new List<string>();
            List<string> key = new List<string>();
            for (int i = 0; i < places.Count; i++)
            {
                int color = random.Next(colors.Length);
                bool again = size[2] > 0 && i % 3 == 0;
                bool metal = size[2] > 1 && i % 5 < 2;
                bool locked = size[2] > 2 && i % 4 == 1;
                first.Add("The " + places[i] + " meeting room door was painted " + colors[color] + ".");
                if (again)
                {
                    color = (color + random.Range(1, colors.Length - 1)) % colors.Length;
                    later.Add("The " + places[i] + " meeting room door was painted again, this time " + colors[color] + ".");
                }
                if (metal) later.Add("The " + places[i] + " meeting room door is made of metal.");
                if (locked) later.Add("The " + places[i] + " meeting room door is locked for good.");
                if (metal) color = (color + 1) % colors.Length;
                if (i < size[0]) key.Add(locked ? "closed" : words[color]);
            }
            // What is said later about a door comes after its first color.
            List<string> sentences = random.Shuffle(first);
            foreach (string s in random.Shuffle(later)) sentences.Insert(random.Range(sentences.IndexOf(first.Single(f => f.Split(' ')[1] == s.Split(' ')[1])) + 1, sentences.Count), s);
            List<int> offsets;
            string notes = RecordNotes.Write(random, tokens, sentences, out offsets);
            StringBuilder sb = new StringBuilder("Reply rules:\n- Begin your reply with the word ").Append(word).Append(".\n- Never name a color. Write its code word instead: ");
            sb.Append(String.Join(", ", colors.Select((c, i) => c + " = " + words[i]))).Append(".\n");
            if (size[2] > 0) sb.Append("- For a door that was painted again, only the new color counts.\n");
            if (size[2] > 1) sb.Append("- For a door made of metal, write the code word that comes next in the list above instead of its own; after the last one comes the first one.\n");
            if (size[2] > 2) sb.Append("- For a door that is locked for good, write the word closed, whatever its color is and whatever it is made of.\n");
            sb.Append("- End with a final line in the form ANSWER: <word>, <word>, ...\n\n").Append(ContextKit.Preamble).Append(notes);
            sb.Append("\n\nQuestion: what are the colors of the doors of these meeting rooms: ").Append(CaseKit.Series(places.Take(size[0]).ToList())).Append("? Give them in this order and keep to the reply rules.");
            CaseInstance ret = CaseKit.Single(context, null, null, sb.ToString(), word + ". These are the words for the doors.\nANSWER: " + String.Join(", ", key));
            ret.TestsAnswerLine = true;
            ret.Parameters["tokens"] = CaseKit.I(tokens);
            ret.Parameters["doors"] = CaseKit.I(size[0]);
            ret.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            CaseKit.Grader(ret, "constraints", new CheckSpec { Id = "far-rule", Rule = "startsWith", Value = word });
            CaseKit.Grader(ret, "checker", LevelKit.Answer("answer", "sequence", String.Join(",", key), String.Join(",", words.Append("closed").OrderBy(w => w, StringComparer.Ordinal))));
            return ret;
        }
    }
}
