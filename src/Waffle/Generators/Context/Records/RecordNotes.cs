namespace Waffle.Generators.Context.Records
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Meeting notes with sentences placed over their whole length, in a given order.
    /// </summary>
    internal static class RecordNotes
    {
        // Notes of about the wanted length in tokens. Offsets are the places of the sentences in the notes.
        internal static string Write(SeededRandom random, int tokens, IReadOnlyList<string> sentences, out List<int> offsets)
        {
            string filler = Filler.Generate(random, Math.Max(1000, ContextKit.FillerChars(tokens) - sentences.Sum(s => s.Length + 1)));
            List<int> places = sentences.Select(s => Filler.Boundary(filler, random.Next(filler.Length))).OrderBy(p => p).ToList();
            StringBuilder sb = new StringBuilder(tokens * 4);
            offsets = new List<int>();
            int copied = 0;
            for (int i = 0; i < sentences.Count; i++)
            {
                sb.Append(filler, copied, places[i] - copied);
                copied = places[i];
                if (sb.Length > 0 && !Char.IsWhiteSpace(sb[^1])) sb.Append(' ');
                offsets.Add(sb.Length);
                sb.Append(sentences[i]);
                if (copied < filler.Length) sb.Append(' ');
            }
            sb.Append(filler, copied, filler.Length - copied);
            return sb.ToString();
        }
    }
}
