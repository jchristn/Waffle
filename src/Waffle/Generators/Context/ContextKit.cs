namespace Waffle.Generators.Context
{
    using System;
    using System.Collections.Generic;
    using Waffle.Hashing;
    using Waffle.Generators.Text;

    /// <summary>
    /// Shared pieces of the context generators: the known-flaw model name, codes, and the prompt preamble.
    /// </summary>
    public static class ContextKit
    {
        /// <summary>
        /// Known-flaw model that cannot see past a fixed number of characters.
        /// </summary>
        public const string ShortsightedModel = "Shortsighted";

        /// <summary>
        /// Characters reserved for the preamble, question and answer when sizing filler to a token target.
        /// </summary>
        public const int Overhead = 800;

        /// <summary>
        /// Text before the document in every context prompt.
        /// </summary>
        public const string Preamble = "Below is a long set of meeting notes. Read all of it, then answer the question at the end.\n\n";

        /// <summary>
        /// A random access code such as QT4821.
        /// </summary>
        /// <param name="random">Seeded random.</param>
        /// <returns>Code.</returns>
        public static string Code(SeededRandom random)
        {
            ArgumentNullException.ThrowIfNull(random);
            const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZ";
            return letters[random.Next(letters.Length)].ToString() + letters[random.Next(letters.Length)] + random.Range(1000, 9999);
        }

        /// <summary>
        /// Filler length in characters for a target length in tokens (4 characters per token).
        /// </summary>
        /// <param name="tokens">Target tokens.</param>
        /// <returns>Characters.</returns>
        public static int FillerChars(int tokens)
        {
            return (int)Math.Clamp(tokens * 4L - Overhead, 1000, Int32.MaxValue / 2);
        }

        /// <summary>
        /// Distinct places for vaults or warehouses.
        /// </summary>
        /// <param name="random">Seeded random.</param>
        /// <param name="count">How many.</param>
        /// <returns>Places.</returns>
        public static List<string> Places(SeededRandom random, int count)
        {
            ArgumentNullException.ThrowIfNull(random);
            return random.Sample(WordBank.Places, Guard.Range(count, 0, WordBank.Places.Count, nameof(count))!.Value);
        }
    }
}
