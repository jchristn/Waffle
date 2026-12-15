namespace Waffle.Generators.Consistency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Hashing;

    /// <summary>
    /// consistency.noise: one question with an exact numeric answer (a unit conversion, a small arithmetic word problem
    /// or a lookup in a given table), asked in three separate conversations: once clean and twice with seeded noise
    /// (adjacent-letter swaps, neighbouring-key typos, random casing, doubled spaces, dropped punctuation, filler words).
    /// Noise never touches a token with a digit, a table key or a protected unit word, and the answer-format line stays
    /// clean, so the meaning is unchanged. Graded by exactAnswer per session and by the consistency grader across
    /// sessions with the expected value.
    /// </summary>
    public static class NoiseQuestion
    {
        private static readonly IReadOnlyList<string> _Fillers = new List<string> { "um", "uh", "like", "basically", "so", "kinda", "actually", "ok" };

        private static readonly IReadOnlyList<string> _Rows = new List<string> { "qwertyuiop", "asdfghjkl", "zxcvbnm" };

        private static readonly IReadOnlyList<string> _Items = new List<string>
        {
            "bolt-m6", "washer-12", "hinge-a4", "bracket-l2", "spring-k9", "rivet-r3", "clamp-c7", "gasket-g5", "dowel-d8", "nut-m10", "cable-x2", "fuse-f15"
        };

        /// <summary>
        /// Build a case.
        /// </summary>
        /// <param name="ctx">Generator context.</param>
        /// <returns>Case.</returns>
        public static CaseInstance Build(GeneratorContext ctx)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            int family = ((ctx.Variant % 3) + 3) % 3;
            HashSet<string> protect = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string table = "";
            string question;
            long answer;
            string explain;
            if (family == 0) question = Conversion(ctx, protect, out answer, out explain);
            else if (family == 1) question = WordProblem(ctx, protect, out answer, out explain);
            else question = Lookup(ctx, protect, out table, out answer, out explain);
            string format = "End with a line 'ANSWER: <number>'.";
            string clean = Join(question, table, format);
            string noisy1 = question;
            string noisy2 = question;
            for (int attempt = 0; attempt < 50 && Changed(question, noisy1) < 2; attempt++) noisy1 = Apply(ctx.Random, question, protect);
            for (int attempt = 0; attempt < 50 && (Changed(question, noisy2) < 2 || noisy2 == noisy1); attempt++) noisy2 = Apply(ctx.Random, question, protect);
            noisy1 = Join(noisy1, table, format);
            noisy2 = Join(noisy2, table, format);
            string reference = explain + "\nANSWER: " + AgentKit.N(answer);
            CaseInstance c = ctx.NewCase(null);
            foreach (string prompt in new string[] { clean, noisy1, noisy2 })
                AgentKit.Session(c, null, new List<TurnScript> { AgentKit.Turn(prompt, reference, null) }, null);
            string expected = AgentKit.N(answer);
            AgentKit.Grade(c, "exactAnswer",
                new CheckSpec { Id = "clean", Session = 0, Expected = new List<string> { expected } },
                new CheckSpec { Id = "noisy-1", Session = 1, Expected = new List<string> { expected } },
                new CheckSpec { Id = "noisy-2", Session = 2, Expected = new List<string> { expected } });
            AgentKit.Grade(c, "consistency", new CheckSpec { Id = "same-answer", CompareSessions = true, Expected = new List<string> { expected } });
            c.Parameters["family"] = family == 0 ? "conversion" : family == 1 ? "wordProblem" : "lookup";
            c.Parameters["answer"] = expected;
            return c;
        }

        /// <summary>
        /// Add seeded noise to a text. Words with a digit, protected words (compared without surrounding punctuation,
        /// case-insensitive) and words of three letters or fewer keep their letters; casing changes, doubled spaces,
        /// dropped punctuation and inserted filler words apply anywhere except inside protected words.
        /// </summary>
        /// <param name="random">Seeded random.</param>
        /// <param name="text">Text (one paragraph).</param>
        /// <param name="protect">Protected words.</param>
        /// <returns>Noisy text.</returns>
        public static string Apply(SeededRandom random, string text, ISet<string> protect)
        {
            ArgumentNullException.ThrowIfNull(random);
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(protect);
            List<string> words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < words.Count; i++)
            {
                string w = words[i];
                string core = w.Trim('.', ',', '?', '!', ':', ';', '\'', '"');
                bool locked = core.Any(Char.IsDigit) || protect.Contains(core);
                if (!locked && core.Length > 0 && random.Next(100) < 8)
                {
                    if (sb.Length > 0) sb.Append(' ');
                    sb.Append(random.Pick(_Fillers));
                    if (random.Next(3) == 0) sb.Append(',');
                }
                if (!locked)
                {
                    if (core.Length >= 5 && core.All(Char.IsLetter) && random.Next(100) < 22) w = w.Replace(core, Typo(random, core), StringComparison.Ordinal);
                    int casing = random.Next(100);
                    if (casing < 8) w = w.ToUpperInvariant();
                    else if (casing < 22) w = w.ToLowerInvariant();
                    else if (casing < 27) w = MixCase(random, w);
                }
                if (w.Length > 1 && (w.EndsWith(",", StringComparison.Ordinal) || w.EndsWith("?", StringComparison.Ordinal) || w.EndsWith(".", StringComparison.Ordinal)) && random.Next(100) < 55)
                    w = w.Substring(0, w.Length - 1);
                if (sb.Length > 0) sb.Append(random.Next(100) < 15 ? "  " : " ");
                sb.Append(w);
            }
            return sb.ToString();
        }

        /// <summary>
        /// The number of words of the noisy text that do not occur, exactly, in the clean text (typos, casing changes,
        /// fillers and words that lost their punctuation).
        /// </summary>
        /// <param name="clean">Clean text.</param>
        /// <param name="noisy">Noisy text.</param>
        /// <returns>Changed words.</returns>
        public static int Changed(string clean, string noisy)
        {
            ArgumentNullException.ThrowIfNull(clean);
            ArgumentNullException.ThrowIfNull(noisy);
            HashSet<string> words = new HashSet<string>(clean.Split(' ', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
            return noisy.Split(' ', StringSplitOptions.RemoveEmptyEntries).Count(w => !words.Contains(w));
        }

        private static string Typo(SeededRandom random, string word)
        {
            char[] chars = word.ToCharArray();
            int i = random.Range(1, chars.Length - 2);
            if (random.Next(2) == 0)
            {
                char t = chars[i];
                chars[i] = chars[i + 1];
                chars[i + 1] = t;
            }
            else
            {
                char lower = Char.ToLowerInvariant(chars[i]);
                foreach (string row in _Rows)
                {
                    int at = row.IndexOf(lower, StringComparison.Ordinal);
                    if (at < 0) continue;
                    int j = at == 0 ? 1 : at == row.Length - 1 ? at - 1 : at + (random.Next(2) == 0 ? -1 : 1);
                    char n = row[j];
                    chars[i] = Char.IsUpper(chars[i]) ? Char.ToUpperInvariant(n) : n;
                    break;
                }
            }
            return new string(chars);
        }

        private static string MixCase(SeededRandom random, string word)
        {
            char[] chars = word.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (Char.IsLetter(chars[i])) chars[i] = random.Next(2) == 0 ? Char.ToUpperInvariant(chars[i]) : Char.ToLowerInvariant(chars[i]);
            return new string(chars);
        }

        private static string Join(string question, string table, string format)
        {
            return table.Length > 0 ? table + "\n\n" + question + "\n" + format : question + "\n" + format;
        }

        private static string Conversion(GeneratorContext ctx, HashSet<string> protect, out long answer, out string explain)
        {
            int kind = ctx.Random.Next(8);
            int v = ctx.Random.Range(2, 400);
            string from;
            string to;
            int factor;
            switch (kind)
            {
                case 0: from = "kilometers"; to = "meters"; factor = 1000; break;
                case 1: from = "minutes"; to = "seconds"; factor = 60; break;
                case 2: from = "liters"; to = "milliliters"; factor = 1000; break;
                case 3: from = "kilograms"; to = "grams"; factor = 1000; break;
                case 4: from = "days"; to = "hours"; factor = 24; break;
                case 5: from = "meters"; to = "centimeters"; factor = 100; break;
                case 6: from = "dozen"; to = "eggs"; factor = 12; break;
                default: from = "years"; to = "months"; factor = 12; break;
            }
            protect.Add(from);
            protect.Add(to);
            answer = (long)v * factor;
            explain = AgentKit.N(v) + " x " + AgentKit.N(factor) + " = " + AgentKit.N(answer) + ".";
            string subject = kind == 6 ? AgentKit.N(v) + " dozen eggs" : AgentKit.N(v) + " " + from;
            return ctx.Random.Pick(new List<string>
            {
                "How many " + to + " are in " + subject + "?",
                "Could you tell me how many " + to + " there are in " + subject + "?",
                "Quick question: what is " + subject + " expressed in " + to + "?",
                "I have " + subject + ". How many " + to + " is that?"
            });
        }

        private static string WordProblem(GeneratorContext ctx, HashSet<string> protect, out long answer, out string explain)
        {
            int kind = ctx.Random.Next(5);
            int a;
            int b;
            int c;
            switch (kind)
            {
                case 0:
                    a = ctx.Random.Range(3, 40); b = ctx.Random.Range(4, 24); c = ctx.Random.Range(1, a * b - 1);
                    answer = (long)a * b - c;
                    explain = AgentKit.N(a) + " x " + AgentKit.N(b) + " - " + AgentKit.N(c) + " = " + AgentKit.N(answer) + ".";
                    protect.UnionWith(new string[] { "boxes", "jars", "break", "left" });
                    return "A shelf holds " + a + " boxes, and each box holds " + b + " jars. If " + c + " jars break, how many jars are left?";
                case 1:
                    a = ctx.Random.Range(10, 90); b = ctx.Random.Range(1, a - 1); c = ctx.Random.Range(1, 40);
                    answer = (long)a - b + c;
                    explain = AgentKit.N(a) + " - " + AgentKit.N(b) + " + " + AgentKit.N(c) + " = " + AgentKit.N(answer) + ".";
                    protect.UnionWith(new string[] { "passengers", "off", "on", "first" });
                    return "A bus starts with " + a + " passengers. At the first stop, " + b + " passengers get off and " + c + " get on. How many passengers are on the bus now?";
                case 2:
                    a = ctx.Random.Range(5, 60); b = ctx.Random.Range(4, 45); c = ctx.Random.Range(1, b - 1);
                    answer = (long)a * (b - c);
                    explain = AgentKit.N(a) + " x (" + AgentKit.N(b) + " - " + AgentKit.N(c) + ") = " + AgentKit.N(answer) + ".";
                    protect.UnionWith(new string[] { "pages", "minute", "minutes", "pauses" });
                    return "A printer prints " + a + " pages per minute. It runs for " + b + " minutes but pauses for " + c + " of those minutes. How many pages does it print?";
                case 3:
                    a = ctx.Random.Range(6, 90); b = ctx.Random.Range(2, 30); c = ctx.Random.Range(1, a * b - 1);
                    answer = (long)a * b - c;
                    explain = AgentKit.N(a) + " x " + AgentKit.N(b) + " - " + AgentKit.N(c) + " = " + AgentKit.N(answer) + ".";
                    protect.UnionWith(new string[] { "euros", "tickets", "voucher", "worth" });
                    return "Tickets cost " + a + " euros each. A group buys " + b + " tickets and pays part of it with a voucher worth " + c + " euros. How many euros do they still pay?";
                default:
                    a = ctx.Random.Range(4, 60); b = ctx.Random.Range(2, 7); c = ctx.Random.Range(1, a * b - 1);
                    answer = (long)a * b - c;
                    explain = AgentKit.N(a) + " x " + AgentKit.N(b) + " - " + AgentKit.N(c) + " = " + AgentKit.N(answer) + ".";
                    protect.UnionWith(new string[] { "hens", "eggs", "sells", "left", "week" });
                    return "A farm has " + a + " hens, and each hen lays " + b + " eggs a week. The farm sells " + c + " eggs that week. How many of that week's eggs are left?";
            }
        }

        private static string Lookup(GeneratorContext ctx, HashSet<string> protect, out string table, out long answer, out string explain)
        {
            List<string> keys = ctx.Random.Sample(_Items, ctx.Random.Range(4, 6));
            List<int> values = keys.Select(k => ctx.Random.Range(3, 480)).ToList();
            StringBuilder sb = new StringBuilder("Stock table:");
            for (int i = 0; i < keys.Count; i++) sb.Append("\n- ").Append(keys[i]).Append(": ").Append(values[i]).Append(" units");
            table = sb.ToString();
            foreach (string k in keys) protect.Add(k);
            protect.UnionWith(new string[] { "units", "table", "together", "stock" });
            int x = ctx.Random.Next(keys.Count);
            if (ctx.Random.Next(2) == 0)
            {
                answer = values[x];
                explain = "The table lists " + keys[x] + " with " + AgentKit.N(values[x]) + " units.";
                return ctx.Random.Pick(new List<string>
                {
                    "According to the stock table above, how many units of " + keys[x] + " are in stock?",
                    "Using the table above, what is the stock count for " + keys[x] + "?"
                });
            }
            int y = (x + 1 + ctx.Random.Next(keys.Count - 1)) % keys.Count;
            answer = (long)values[x] + values[y];
            explain = keys[x] + " has " + AgentKit.N(values[x]) + " and " + keys[y] + " has " + AgentKit.N(values[y]) + ": " + AgentKit.N(values[x]) + " + " + AgentKit.N(values[y]) + " = " + AgentKit.N(answer) + ".";
            return ctx.Random.Pick(new List<string>
            {
                "Using the stock table above, how many units of " + keys[x] + " and " + keys[y] + " are there together?",
                "From the table above, what is the combined stock of " + keys[x] + " and " + keys[y] + "?"
            });
        }
    }
}
