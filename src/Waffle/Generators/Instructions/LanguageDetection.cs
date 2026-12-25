namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;

    /// <summary>
    /// The result of LanguageDetector.Detect: words counted, function-word hits per language, and the decision.
    /// </summary>
    public class LanguageDetection
    {
        private int _Words = 0;
        private Dictionary<string, double> _Hits = new Dictionary<string, double>(StringComparer.Ordinal);

        /// <summary>
        /// Words counted (letter runs outside URLs, inline code and tokens with digits).
        /// </summary>
        public int Words
        {
            get { return _Words; }
            set { _Words = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Function-word score per language code (en, es, fr, de, pt, it): a word listed for k languages adds 1/k to
        /// each of them.
        /// </summary>
        public Dictionary<string, double> Hits
        {
            get { return _Hits; }
            set { _Hits = value ?? new Dictionary<string, double>(StringComparer.Ordinal); }
        }

        /// <summary>
        /// The language with the most hits, or null when no language has a hit.
        /// </summary>
        public string? Best { get; set; } = null;

        /// <summary>
        /// The language with the second most hits, or null.
        /// </summary>
        public string? RunnerUp { get; set; } = null;

        /// <summary>
        /// Score of a language, 0 when it has none.
        /// </summary>
        /// <param name="language">Language code.</param>
        /// <returns>Score.</returns>
        public double HitsOf(string? language)
        {
            double n;
            if (language != null && Hits.TryGetValue(language, out n)) return n;
            return 0;
        }

        /// <summary>
        /// A short summary for check evidence, for example "es 14.5, pt 2.3 of 62 words".
        /// </summary>
        /// <returns>Text.</returns>
        public string Describe()
        {
            List<string> parts = new List<string>();
            foreach (string code in LanguageDetector.Codes)
                if (HitsOf(code) > 0) parts.Add(code + " " + HitsOf(code).ToString("0.#", CultureInfo.InvariantCulture));
            return (parts.Count == 0 ? "no function words" : String.Join(", ", parts)) + " of " + Words + " words";
        }
    }
}
