namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Detects which of six languages (English, Spanish, French, German, Portuguese, Italian) a text is written in,
    /// from function-word frequencies. Method: URLs, inline code spans (backticks) and tokens containing a digit are
    /// removed; the rest is split into lowercase letter runs (an apostrophe splits, so "l'article" gives "l" and
    /// "article"). Each language has a list of about 60 to 90 frequent function words (articles, pronouns, prepositions,
    /// conjunctions, auxiliaries, greetings) and a few forms of "send", because reports of shipments are often terse. A word listed for k languages adds 1/k to the score of each, so shared
    /// words ("de", "la", "que") count a little and words of one language ("the", "und", "très", "não") count fully.
    /// A text is in language L when L has the highest score, the score is at least <see cref="MinScore"/>, it is at
    /// least <see cref="MinShare"/> of all counted words, and it is at least <see cref="MinRatio"/> times the score of
    /// the runner-up.
    /// </summary>
    public static class LanguageDetector
    {
        /// <summary>
        /// Minimum score of the expected language.
        /// </summary>
        public const double MinScore = 3.0;

        /// <summary>
        /// Minimum score of the expected language as a share of all counted words.
        /// </summary>
        public const double MinShare = 0.10;

        /// <summary>
        /// Minimum ratio of the expected language's score to the runner-up's score.
        /// </summary>
        public const double MinRatio = 1.5;

        /// <summary>
        /// Supported language codes.
        /// </summary>
        public static readonly IReadOnlyList<string> Codes = new List<string> { "en", "es", "fr", "de", "pt", "it" };

        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);
        private static readonly Regex _Url = new Regex(@"(?:https?://|www\.)\S+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Code = new Regex(@"`[^`\n]*`", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Token = new Regex(@"[\p{L}\p{N}]+", RegexOptions.CultureInvariant, _Timeout);

        private static readonly Dictionary<string, string> _Raw = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["en"] = "the and of to is are was were with for this that these those you your it its be been have has had will would from at we our not can please which an by as or if all there they their about thanks here what when how should could into than then also just my me do does did any after before must each us",
            ["es"] = "a el la los las lo le les del al de y en que por para con es está están son una un unos unas muy también pero usted ustedes su sus nuestro nuestra nuestros gracias hay puede pueden podemos este esta esto mi se cuando donde ya hemos tiene tienen ha sobre desde hasta cómo qué hola según así durante entre sin todos todo algo debe más después aquí ahora ese esa eso otro otra si cada todas fueron han envió enviaron enviado enviados",
            ["fr"] = "le la les des du de et est sont une un pour avec dans nous vous sur pas qui que ce cette ces au aux mais très votre vos notre nos merci être ne je il elle ou en été avons avez sera peut pouvez bonjour aussi déjà leur lui où si à dès sous chaque doit après plus jusqu on sinon ont cela tous toutes envoyé envoyés envoyées expédié expédiés expédiées",
            ["de"] = "der die das und ist nicht mit für ein eine einen einem einer dem den des zu auf sie wir ich es sich auch bitte werden wird haben hat von bei oder aber noch nach ihr ihre ihnen ihren kann können vielen dank sind im am um wie wenn dass unser unsere hallo gerne bis zum zur aus vom muss jede jeder sonst etwa in danke alle allen war waren wurden diese dieser zusammen insgesamt verschickt versandt gesendet",
            ["pt"] = "o os a as do da dos das de não é são com uma um para por seu sua seus suas você vocês nós está estão também obrigado obrigada mas em no na nos nas ao aos pelo pela isso este esta muito já foi ser ter tem como quando pode podemos olá nosso nossa até sobre se que e num cerca após ela ele caso cada foram todos todas tudo nesta desta enviou enviaram enviadas enviados",
            ["it"] = "a il lo gli la le i della delle dei degli del al alla dal dalla nel nella ai e ed è di che non per con una un sono questo questa anche molto grazie ma più ci si vostro vostra suo sua può possiamo essere abbiamo ha ho buongiorno ciao salve sarà come quando già dell all entro fino ogni circa altrimenti prima viene dopo sul in tutti tutte stati state spedito spediti spedite inviato inviate"
        };

        private static readonly Dictionary<string, Dictionary<string, double>> _Weights = Build();

        /// <summary>
        /// The weight a word adds to a language (1/k when it is listed for k languages, 0 when not listed).
        /// </summary>
        /// <param name="language">Language code.</param>
        /// <param name="word">Lowercase word.</param>
        /// <returns>Weight.</returns>
        public static double WeightOf(string language, string word)
        {
            ArgumentNullException.ThrowIfNull(language);
            ArgumentNullException.ThrowIfNull(word);
            Dictionary<string, double>? map;
            double w;
            if (language != null && word != null && _Weights.TryGetValue(language, out map) && map.TryGetValue(word, out w)) return w;
            return 0;
        }

        /// <summary>
        /// Score every language.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Detection.</returns>
        public static LanguageDetection Detect(string? text)
        {
            LanguageDetection d = new LanguageDetection();
            foreach (string code in Codes) d.Hits[code] = 0;
            if (String.IsNullOrEmpty(text)) return d;
            string s = _Code.Replace(_Url.Replace(text, " "), " ");
            foreach (Match m in _Token.Matches(s))
            {
                string w = m.Value;
                if (w.Any(Char.IsDigit)) continue;
                d.Words++;
                string lower = w.ToLowerInvariant();
                foreach (string code in Codes)
                {
                    double weight;
                    if (_Weights[code].TryGetValue(lower, out weight)) d.Hits[code] += weight;
                }
            }
            List<string> ranked = new List<string>();
            for (int i = 0; i < Codes.Count; i++)
                if (d.Hits[Codes[i]] > 0) ranked.Add(Codes[i]);
            ranked = ranked.OrderByDescending(c => d.Hits[c]).ToList();
            d.Best = ranked.Count > 0 ? ranked[0] : null;
            d.RunnerUp = ranked.Count > 1 ? ranked[1] : null;
            return d;
        }

        /// <summary>
        /// True when the text is written in the language, by the thresholds documented on the class.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="language">Expected language code.</param>
        /// <param name="evidence">What was found.</param>
        /// <returns>True when it is.</returns>
        public static bool IsLanguage(string? text, string language, out string evidence)
        {
            ArgumentNullException.ThrowIfNull(language);
            LanguageDetection d = Detect(text);
            double score = d.HitsOf(language);
            string? other = d.Best == language ? d.RunnerUp : d.Best;
            double otherScore = d.HitsOf(other);
            bool ok = d.Best == language
                && score >= MinScore
                && score >= MinShare * d.Words
                && score >= MinRatio * otherScore;
            evidence = (ok ? "written in " : "not written in ") + language + " (" + d.Describe() + ")";
            return ok;
        }

        private static Dictionary<string, Dictionary<string, double>> Build()
        {
            Dictionary<string, int> seen = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, HashSet<string>> raw = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> kvp in _Raw)
            {
                HashSet<string> words = new HashSet<string>(kvp.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
                raw[kvp.Key] = words;
                foreach (string w in words)
                {
                    int n;
                    seen.TryGetValue(w, out n);
                    seen[w] = n + 1;
                }
            }
            Dictionary<string, Dictionary<string, double>> ret = new Dictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, HashSet<string>> kvp in raw)
            {
                Dictionary<string, double> map = new Dictionary<string, double>(StringComparer.Ordinal);
                foreach (string w in kvp.Value) map[w] = 1.0 / seen[w];
                ret[kvp.Key] = map;
            }
            return ret;
        }
    }
}
