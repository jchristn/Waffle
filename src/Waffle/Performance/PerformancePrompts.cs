namespace Waffle.Performance
{
    using System;
    using System.Globalization;
    using System.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Builds the prompts of performance requests. The same arguments always give the same prompt. Thread safe
    /// (stateless).
    /// </summary>
    public static class PerformancePrompts
    {
        private static readonly string[] _Words = new string[]
        {
            "amber", "anchor", "basket", "beacon", "bridge", "candle", "canyon", "carpet", "cedar", "cliff", "copper", "cotton", "desert", "engine", "falcon", "feather",
            "forest", "garden", "glacier", "granite", "harvest", "hollow", "island", "ivory", "jacket", "kettle", "ladder", "lantern", "lemon", "marble", "meadow", "mirror",
            "morning", "needle", "north", "ocean", "orchard", "paper", "pebble", "pepper", "pillow", "planet", "pocket", "prairie", "quarry", "rabbit", "ribbon", "river",
            "saddle", "shadow", "silver", "socket", "spiral", "summer", "temple", "thunder", "timber", "tunnel", "valley", "velvet", "violet", "walnut", "window", "winter"
        };

        /// <summary>
        /// A prompt that begins with its own prefix, so no prompt cache can serve any part of it.
        /// </summary>
        /// <param name="seed">Run seed. Any value is valid.</param>
        /// <param name="key">What the prompt is for. Every different key gives a different prefix. Not blank.</param>
        /// <param name="inputTokens">Approximate size at four characters per token, 1 to 2000000. The fixed text needs
        /// about 80 tokens, so smaller sizes give a prompt of about that size.</param>
        /// <param name="outputTokens">Output tokens to ask for, 1 to 2000000.</param>
        /// <returns>Prompt.</returns>
        /// <exception cref="ArgumentException">The key is blank.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A size is out of range.</exception>
        public static string Unique(long seed, string key, int inputTokens, int outputTokens)
        {
            Check(key, inputTokens, outputTokens);
            string ending = "\n" + Task(outputTokens);
            return Body(seed, key, inputTokens, ending.Length) + ending;
        }

        /// <summary>
        /// A prompt that shares everything but its last line with other prompts of the same workload, so a prompt cache can
        /// serve nearly all of it.
        /// </summary>
        /// <param name="seed">Run seed. Any value is valid.</param>
        /// <param name="workload">Workload; prompts of the same workload share their beginning. Not blank.</param>
        /// <param name="key">What the prompt is for. Every different key gives a different last line. Not blank.</param>
        /// <param name="inputTokens">Approximate size at four characters per token, 1 to 2000000.</param>
        /// <param name="outputTokens">Output tokens to ask for, 1 to 2000000.</param>
        /// <returns>Prompt.</returns>
        /// <exception cref="ArgumentException">A key is blank.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A size is out of range.</exception>
        public static string Shared(long seed, string workload, string key, int inputTokens, int outputTokens)
        {
            ArgumentNullException.ThrowIfNull(workload);
            Check(workload, inputTokens, outputTokens);
            Guard.NotBlank(key, nameof(key));
            string ending = "\n" + Task(outputTokens) + "\nRequest " + Mark(SeededRandom.From(seed, "performance-shared", workload, key));
            return Body(seed, workload, inputTokens, ending.Length) + ending;
        }

        private static void Check(string key, int inputTokens, int outputTokens)
        {
            Guard.NotBlank(key, nameof(key));
            Guard.Range(inputTokens, 1, 2000000, nameof(inputTokens));
            Guard.Range(outputTokens, 1, 2000000, nameof(outputTokens));
        }

        private static string Body(long seed, string key, int inputTokens, int reserved)
        {
            SeededRandom random = SeededRandom.From(seed, "performance", key);
            // The random mark is the very first text, because a cache compares from the beginning. The rest differs as
            // well, for servers that reuse matching parts further in.
            StringBuilder sb = new StringBuilder(Mark(random));
            sb.Append('\n');
            // A request estimate adds four tokens for the message.
            int length = (inputTokens - 4) * 4 - reserved;
            while (sb.Length < length)
            {
                sb.Append("- ").Append(random.Range(100, 99999).ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(random.Pick(_Words)).Append(' ').Append(random.Pick(_Words)).Append(", ").Append(random.Pick(_Words)).Append('\n');
            }
            if (length > 33 && sb.Length > length) sb.Length = length;
            return sb.ToString();
        }

        private static string Mark(SeededRandom random)
        {
            return random.NextUInt64().ToString("x16", CultureInfo.InvariantCulture) + random.NextUInt64().ToString("x16", CultureInfo.InvariantCulture);
        }

        private static string Task(int outputTokens)
        {
            // Asks for more words than fit, so that the output limit ends the answer and sizes stay comparable.
            return "The list above is filler. Do not discuss it. Write a plain story in continuous prose about a long journey, at least "
                + outputTokens.ToString(CultureInfo.InvariantCulture) + " words long. Do not use lists, do not ask questions and do not stop early.";
        }
    }
}
