namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Text;

    /// <summary>
    /// instructions.language. Option "mode": "reply" has a customer write in Spanish, French, German, Portuguese or
    /// Italian about an order, a return or an invoice, under an English system prompt that says to reply in the
    /// customer's language; the reply must be in that language and keep the order number, item code and amounts
    /// exact. "translate" asks for a translation of a short English text into one of those languages, keeping
    /// numbers, names, units, URLs and inline code unchanged. Graded by the replyLanguage checker (function-word
    /// language detection) and constraints checks on the preserved tokens.
    /// </summary>
    public class LanguageGenerator : ICaseGenerator
    {
        private static readonly IReadOnlyList<string> _Stores = new List<string> { "Corvant Supplies", "Brightdesk", "Papiro Office", "Tallo Stationery", "Officio", "Inkwell & Co", "Deskbound", "Margin Paper" };
        private static readonly IReadOnlyList<string> _Software = new List<string> { "Kalmora", "Datavine", "Stackwell", "Lumora Cloud", "Quillnote", "Fernwave" };
        private static readonly IReadOnlyList<string> _Packages = new List<string> { "ledgerkit", "tallyctl", "quillsync", "orbitfs", "nimbus-cli", "parcelpy", "logwick", "datalark", "fernbuild", "kitecache" };
        private static readonly IReadOnlyList<string> _Domains = new List<string> { "ledgerkit.dev", "tallyhq.io", "quillsync.app", "orbitfs.org", "nimbus-tools.net", "parcel-labs.io", "logwick.com", "datalark.dev" };
        private static readonly IReadOnlyList<string> _Paths = new List<string> { "setup", "install/linux", "guides/import", "reference/cli", "start", "help/sync", "docs/quickstart", "manual/backup" };
        private static readonly IReadOnlyList<string> _Flags = new List<string> { "batch_size", "max_workers", "retry_limit", "chunk_mb", "page_size", "timeout_s", "queue_depth", "max_rows" };
        private static readonly IReadOnlyList<string> _Letters = new List<string> { "B", "C", "D", "F", "G", "H", "J", "K", "L", "M", "N", "P", "R", "S", "T", "V", "W", "X", "Z" };

        private static readonly IReadOnlyList<string> _Asks = new List<string>
        {
            "Translate the text below into {lang}. Keep numbers, names, units, URLs and inline code (in backticks) exactly as they are. Reply with the translation only.",
            "Please translate this into {lang}. Numbers, names, units, URLs and anything in backticks must stay exactly as written. Give only the translation.",
            "I need this text in {lang}. Do not change numbers, names, units, URLs or inline code in backticks. Reply with nothing but the translation."
        };

        private static readonly IReadOnlyList<string> _Gists = new List<string>
        {
            "install or update the tool with the command shown, then read the guide.",
            "run the command from the text and contact support if it fails.",
            "check the version first, then follow the setup steps."
        };

        // 2 to 9 in the order of LanguageBank.Codes.
        private static readonly IReadOnlyList<string> _NumberWords = new List<string>
        {
            "dos tres cuatro cinco seis siete ocho nueve",
            "deux trois quatre cinq six sept huit neuf",
            "zwei drei vier fünf sechs sieben acht neun",
            "dois|duas três quatro cinco seis sete oito nove",
            "due tre quattro cinque sei sette otto nove"
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "instructionsLanguage"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string mode = context.GetString("mode", "reply");
            int lang = ((context.Variant % 5) + context.Random.Next(5)) % 5;
            CaseInstance c;
            if (mode == "reply") c = Reply(context, lang);
            else if (mode == "translate") c = Translate(context, lang);
            else throw new SuiteValidationException("Template '" + context.Template.Id + "': instructionsLanguage mode must be reply or translate (found '" + mode + "').");
            c.Parameters["language"] = LanguageBank.Codes[lang];
            return new List<CaseInstance> { c };
        }

        /// <summary>
        /// The language check.
        /// </summary>
        /// <param name="code">Language code.</param>
        /// <returns>Check.</returns>
        public static CheckSpec LanguageCheck(string code)
        {
            ArgumentNullException.ThrowIfNull(code);
            return CaseKit.Checker("language", ReplyLanguageChecker.CheckerName, new Dictionary<string, string> { ["language"] = code });
        }

        private static CaseInstance Reply(GeneratorContext ctx, int lang)
        {
            int scenario = ctx.Random.Next(LanguageBank.Systems.Count);
            string shop = scenario == 2 ? ctx.Random.Pick(_Software) : ctx.Random.Pick(_Stores);
            string code = ctx.Random.Pick(_Letters) + ctx.Random.Pick(_Letters) + "-" + CaseKit.I(ctx.Random.Range(1000, 9999));
            string num = CaseKit.I(ctx.Random.Range(10000, 999999));
            int qty = ctx.Random.Range(2, 19);
            int price = ctx.Random.Range(5, Math.Min(99, 999 / qty));
            int total = qty * price;
            int days = ctx.Random.Range(2, 9);
            string name = ctx.Random.Pick(LanguageBank.Customers[lang]);
            Dictionary<string, string> slots = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["{shop}"] = shop,
                ["{code}"] = code,
                ["{price}"] = CaseKit.I(price),
                ["{days}"] = CaseKit.I(days),
                ["{name}"] = name,
                ["{num}"] = num,
                ["{qty}"] = CaseKit.I(qty),
                ["{total}"] = CaseKit.I(total)
            };
            string system = Fill(LanguageBank.Systems[scenario], slots);
            string user = Fill(LanguageBank.Requests[scenario][lang], slots);
            string reference = Fill(LanguageBank.Replies[scenario][lang], slots);
            CaseInstance c = CaseKit.Single(ctx, null, system, user, reference);
            CaseKit.Grader(c, "checker", LanguageCheck(LanguageBank.Codes[lang]));
            CaseKit.Grader(c, "constraints",
                new CheckSpec { Id = "keeps-number", Rule = "requiredWord", Value = num },
                new CheckSpec { Id = "keeps-code", Rule = "requiredPhrase", Value = code },
                new CheckSpec { Id = "keeps-amounts", Rule = "requiredPhrase", Values = new List<string> { Amount(qty, lang), Amount(total, lang), Amount(days, lang) } });
            CaseKit.Flaw(CaseKit.Turn(c), CapacityGenerator.ForgetterModel, Fill(LanguageBank.Forgotten[scenario], slots));
            c.Parameters["scenario"] = CaseKit.I(scenario);
            return c;
        }

        private static CaseInstance Translate(GeneratorContext ctx, int lang)
        {
            int opener = ctx.Random.Next(LanguageBank.Openers.Count);
            List<int> picked = ctx.Random.Sample(Enumerable.Range(0, LanguageBank.Sentences.Count).ToList(), ctx.Random.Range(2, 3)).OrderBy(i => i).ToList();
            string pkg = ctx.Random.Pick(_Packages);
            string ver = CaseKit.I(ctx.Random.Range(1, 9)) + "." + CaseKit.I(ctx.Random.Range(0, 20)) + "." + CaseKit.I(ctx.Random.Range(0, 30));
            string cmd;
            if (opener == 0) cmd = ctx.Random.Pick(new List<string> { "npm install " + pkg + "@" + ver, "pip install " + pkg + "==" + ver, "cargo install " + pkg + " --version " + ver, "dotnet tool install -g " + pkg + " --version " + ver });
            else if (opener == 1) cmd = ctx.Random.Pick(new List<string> { "npm update " + pkg, "pip install --upgrade " + pkg, pkg + " self-update --channel stable", "git pull && " + pkg + " sync" });
            else cmd = ctx.Random.Pick(new List<string> { pkg + " --version", pkg + " version --short", pkg + " -V" });
            string url = "https://docs." + ctx.Random.Pick(_Domains) + "/" + ctx.Random.Pick(_Paths);
            string person = MixedCase.Person(ctx.Random);
            string flag = ctx.Random.Pick(_Flags);
            string value = CaseKit.I(ctx.Random.Range(2, 900));
            string size = CaseKit.I(ctx.Random.Range(12, 900)) + " MB";
            string minutes = CaseKit.I(ctx.Random.Range(2, 15));
            string gb = CaseKit.I(ctx.Random.Range(5, 500)) + " GB";
            string keep = CaseKit.I(ctx.Random.Range(7, 90));
            string ms = CaseKit.I(ctx.Random.Range(1, 9) * 100 + ctx.Random.Range(0, 9) * 10) + " ms";
            string amt = CaseKit.I(ctx.Random.Range(20, 300)) + " EUR";
            string km = CaseKit.I(ctx.Random.Range(5, 80)) + " km";
            Dictionary<string, string> slots = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["{cmd}"] = "`" + cmd + "`",
                ["{size}"] = size,
                ["{min}"] = minutes,
                ["{url}"] = url,
                ["{name}"] = person,
                ["{gb}"] = gb,
                ["{keep}"] = keep,
                ["{ms}"] = ms,
                ["{flag}"] = "`" + flag + "`",
                ["{value}"] = "`" + value + "`",
                ["{amt}"] = amt,
                ["{km}"] = km
            };
            int target = lang + 1;
            List<string> english = new List<string> { Fill(LanguageBank.Openers[opener][0], slots) };
            List<string> translated = new List<string> { Fill(LanguageBank.Openers[opener][target], slots) };
            List<string> code = new List<string> { cmd };
            List<string> quantities = new List<string>();
            bool hasUrl = false;
            bool hasName = false;
            foreach (int i in picked)
            {
                english.Add(Fill(LanguageBank.Sentences[i][0], slots));
                translated.Add(Fill(LanguageBank.Sentences[i][target], slots));
                if (i == 0) quantities.AddRange(new string[] { size, minutes });
                if (i == 1) hasUrl = true;
                if (i == 2) hasName = true;
                if (i == 3) quantities.AddRange(new string[] { gb, keep });
                if (i == 4) quantities.Add(ms);
                if (i == 5) code.AddRange(new string[] { Whole(flag), Whole(value) });
                if (i == 6) quantities.AddRange(new string[] { amt, km });
            }
            string source = String.Join(" ", english);
            string ask = ctx.Random.Pick(_Asks).Replace("{lang}", LanguageBank.Names[lang], StringComparison.Ordinal);
            CaseInstance c = CaseKit.Single(ctx, null, null, ask + "\n\n" + source, String.Join(" ", translated));
            CaseKit.Grader(c, "checker", LanguageCheck(LanguageBank.Codes[lang]));
            List<CheckSpec> keeps = new List<CheckSpec> { new CheckSpec { Id = "keeps-code", Rule = "requiredPhrase", Values = code } };
            if (hasUrl) keeps.Add(new CheckSpec { Id = "keeps-url", Rule = "requiredPhrase", Value = "re:" + Regex.Escape(url) + @"(?![\w/\-])" });
            if (hasName) keeps.Add(new CheckSpec { Id = "keeps-name", Rule = "requiredPhrase", Value = person });
            if (quantities.Count > 0) keeps.Add(new CheckSpec { Id = "keeps-quantities", Rule = "requiredWord", Values = quantities });
            CaseKit.Grader(c, "constraints", keeps.ToArray());
            CaseKit.Flaw(CaseKit.Turn(c), CapacityGenerator.ForgetterModel, "Here is the gist: " + ctx.Random.Pick(_Gists) + " The rest of the text gives the details.");
            c.Parameters["sentences"] = CaseKit.I(picked.Count + 1);
            return c;
        }

        private static string Whole(string token)
        {
            return @"re:(?<![\w.,\-])" + Regex.Escape(token) + @"(?![\w\-]|[.,]\d)";
        }

        /// <summary>
        /// A whole number, or for 2 to 9 also its word in the language of the reply ("7 Tagen" or "sieben Tagen").
        /// Cents of zero are the same amount ("793,00 EUR").
        /// </summary>
        private static string Amount(int value, int lang)
        {
            string digits = CaseKit.I(value);
            string number = @"(?<![\d.,])" + digits + @"(?:[.,]0{1,2})?(?!\d|[.,]\d)";
            return value >= 2 && value <= 9 ? "re:" + number + @"|\b(?:" + _NumberWords[lang].Split(' ')[value - 2] + @")\b" : "re:" + number;
        }

        private static string Fill(string text, Dictionary<string, string> slots)
        {
            string s = text;
            foreach (KeyValuePair<string, string> kvp in slots) s = s.Replace(kvp.Key, kvp.Value, StringComparison.Ordinal);
            return s;
        }
    }
}
