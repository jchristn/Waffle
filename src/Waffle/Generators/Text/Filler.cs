namespace Waffle.Generators.Text
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Deterministic filler prose (meeting notes) built from small word pools, so long contexts are generated rather
    /// than stored. Filler contains no digits and none of the words needles use (code, vault, access, crates,
    /// warehouse, door, painted, superseded, final), so a needle is always the only match.
    /// </summary>
    public static class Filler
    {
        private static readonly IReadOnlyList<string> _Subjects = new List<string>
        {
            "The committee", "The planning group", "Our finance team", "The new coordinator", "A visiting auditor", "The design lead",
            "Several volunteers", "The night shift", "The steering board", "A senior engineer", "The support desk", "The editors"
        };

        private static readonly IReadOnlyList<string> _Verbs = new List<string>
        {
            "reviewed", "discussed", "postponed", "summarized", "questioned", "approved", "revisited", "outlined", "compared", "drafted",
            "examined", "set aside"
        };

        private static readonly IReadOnlyList<string> _Objects = new List<string>
        {
            "the quarterly budget", "the travel policy", "the hiring plan", "the training schedule", "the supplier contract",
            "the parking rules", "the cafeteria menu", "the onboarding checklist", "the meeting calendar", "the printing costs",
            "the holiday rota", "the client survey", "the website copy", "the safety briefing", "the recycling program"
        };

        private static readonly IReadOnlyList<string> _Tails = new List<string>
        {
            "without reaching a decision", "after a long debate", "on a quiet afternoon", "before the lunch break", "with little enthusiasm",
            "at the request of the director", "in a brief session", "while waiting for more information", "in some detail",
            "as part of the yearly review", "with several open questions", "for the second time this season"
        };

        private static readonly IReadOnlyList<string> _Asides = new List<string>
        {
            "Nobody raised any objections.", "The minutes were circulated later.", "Coffee ran out early.", "A follow-up was suggested.",
            "Attendance was lower than usual.", "The room was noisy.", "Opinions were divided.", "The notes were brief."
        };

        /// <summary>
        /// Generate at least the given number of characters of filler, ending at a sentence boundary.
        /// </summary>
        /// <param name="random">Seeded random.</param>
        /// <param name="chars">Minimum length. Below zero counts as zero.</param>
        /// <returns>Filler text, paragraphs separated by blank lines.</returns>
        public static string Generate(SeededRandom random, int chars)
        {
            ArgumentNullException.ThrowIfNull(random);
            chars = Math.Clamp(chars, 0, Int32.MaxValue / 2);
            StringBuilder sb = new StringBuilder(chars + 200);
            int inParagraph = 0;
            while (sb.Length < chars)
            {
                if (inParagraph > 0) sb.Append(' ');
                if (random.Next(5) == 0) sb.Append(random.Pick(_Asides));
                else sb.Append(random.Pick(_Subjects)).Append(' ').Append(random.Pick(_Verbs)).Append(' ').Append(random.Pick(_Objects)).Append(' ').Append(random.Pick(_Tails)).Append('.');
                inParagraph++;
                if (inParagraph >= 6 && sb.Length < chars)
                {
                    sb.Append("\n\n");
                    inParagraph = 0;
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// The index of the sentence boundary nearest to a position: just after ". " or a paragraph break, so a needle
        /// inserted there starts a new sentence.
        /// </summary>
        /// <param name="text">Filler.</param>
        /// <param name="position">Target position.</param>
        /// <returns>Insert position.</returns>
        public static int Boundary(string text, int position)
        {
            ArgumentNullException.ThrowIfNull(text);
            if (position <= 0) return 0;
            if (position >= text.Length) return text.Length;
            int i = text.IndexOf(". ", position, StringComparison.Ordinal);
            int j = text.IndexOf(".\n", position, StringComparison.Ordinal);
            int k = i < 0 ? j : (j < 0 ? i : Math.Min(i, j));
            return k < 0 ? text.Length : k + 2;
        }

        /// <summary>
        /// Insert a sentence at a boundary near a position. Returns the new text and sets offset to where the sentence
        /// starts.
        /// </summary>
        /// <param name="text">Filler.</param>
        /// <param name="position">Target position.</param>
        /// <param name="sentence">Sentence to insert.</param>
        /// <param name="offset">Start of the inserted sentence in the result.</param>
        /// <returns>Text with the sentence.</returns>
        public static string Insert(string text, int position, string sentence, out int offset)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(sentence);
            int at = Boundary(text, Math.Clamp(position, 0, text.Length));
            offset = at;
            if (at >= text.Length)
            {
                offset = text.Length + 1;
                return text + " " + sentence;
            }
            return text.Substring(0, at) + sentence + " " + text.Substring(at);
        }
    }
}
