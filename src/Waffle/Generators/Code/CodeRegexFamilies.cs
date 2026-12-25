namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The specification families of code.regex: order ids, ISO dates in a year range, hex colors, semantic
    /// versions, email addresses at one domain, 24-hour times and stock codes. Each draws its parameters from the
    /// seeded random and returns string generators bound to the same random.
    /// </summary>
    public static class CodeRegexFamilies
    {
        /// <summary>
        /// Number of families.
        /// </summary>
        public const int Count = 7;

        private const string _Upper = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        private const string _Lower = "abcdefghijklmnopqrstuvwxyz";
        private const string _Digits = "0123456789";

        private static readonly IReadOnlyList<string> _Labels = new List<string>
        {
            "larkspur", "quillon", "halden", "marrowgate", "tessel", "orinth", "brenna", "calder", "ostrel", "pellam", "wexley", "yarrow"
        };

        private static readonly IReadOnlyList<string> _Tlds = new List<string> { "io", "com", "org", "net", "dev" };

        private static readonly IReadOnlyList<string> _Codes = new List<string>
        {
            "KIT", "BOX", "PAK", "TUB", "CAN", "BAG", "JAR", "VAL", "ROL", "SET", "CUP", "LID"
        };

        /// <summary>
        /// A seeded specification of a random family.
        /// </summary>
        /// <param name="r">Seeded random.</param>
        /// <returns>Specification.</returns>
        public static RegexSpec Random(SeededRandom r)
        {
            ArgumentNullException.ThrowIfNull(r);
            return Build(r, r.Next(Count));
        }

        /// <summary>
        /// A seeded specification of one family.
        /// </summary>
        /// <param name="r">Seeded random.</param>
        /// <param name="family">Family index, 0 to Count - 1. Clamped.</param>
        /// <returns>Specification.</returns>
        public static RegexSpec Build(SeededRandom r, int family)
        {
            ArgumentNullException.ThrowIfNull(r);
            family = Math.Clamp(family, 0, Count - 1);
            switch (family)
            {
                case 0: return OrderId(r);
                case 1: return IsoDate(r);
                case 2: return HexColor(r);
                case 3: return SemVer(r);
                case 4: return Email(r);
                case 5: return Time(r);
                default: return Sku(r);
            }
        }

        private static string Chars(SeededRandom r, string alphabet, int n)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < n; i++) sb.Append(alphabet[r.Next(alphabet.Length)]);
            return sb.ToString();
        }

        private static string ReplaceAt(string s, int index, char c)
        {
            return s.Substring(0, index) + c + s.Substring(index + 1);
        }

        private static string Two(int v)
        {
            return v.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static RegexSpec OrderId(SeededRandom r)
        {
            int letters = r.Range(2, 4);
            int digits = r.Range(3, 6);
            string[] seps = new string[] { "-", "_", "/" };
            string[] sepNames = new string[] { "a hyphen (-)", "an underscore (_)", "a slash (/)" };
            int si = r.Next(3);
            string sep = seps[si];
            string other = r.Pick(new List<string> { "-", "_", "/", ".", ":" }.Where(s => s != sep).ToList());
            Func<string> l = () => Chars(r, _Upper, letters);
            Func<string> d = () => Chars(r, _Digits, digits);
            return new RegexSpec
            {
                Family = "orderId",
                Description = "an order id: exactly " + letters + " uppercase letters A to Z, then " + sepNames[si] + ", then exactly " + digits + " digits",
                Reference = "[A-Z]{" + letters + "}" + sep + "[0-9]{" + digits + "}",
                Loose = "[A-Z]+" + sep + "[0-9]+",
                Positive = () => l() + sep + d(),
                Negatives = new List<Func<string>>
                {
                    () => Chars(r, _Upper, letters - 1) + sep + d(),
                    () => Chars(r, _Upper, letters + 1) + sep + d(),
                    () => ReplaceAt(l(), r.Next(letters), _Lower[r.Next(26)]) + sep + d(),
                    () => l() + sep + Chars(r, _Digits, digits - 1),
                    () => l() + sep + Chars(r, _Digits, digits + 1),
                    () => l() + other + d(),
                    () => l() + d(),
                    () => l() + sep + ReplaceAt(d(), r.Next(digits), _Upper[r.Next(26)])
                }
            };
        }

        private static RegexSpec IsoDate(SeededRandom r)
        {
            int decade = r.Range(0, 3);
            int lo = r.Range(0, 6);
            int hi = r.Range(lo + 1, 9);
            int baseYear = 2000 + decade * 10;
            Func<int> year = () => baseYear + r.Range(lo, hi);
            Func<string> month = () => Two(r.Range(1, 12));
            Func<string> day = () => Two(r.Range(1, 31));
            return new RegexSpec
            {
                Family = "isoDate",
                Description = "a date in the form YYYY-MM-DD with a year from " + (baseYear + lo) + " to " + (baseYear + hi) + ", a month from 01 to 12 and a day from 01 to 31 (do not check how many days each month has)",
                Reference = "(20" + decade + "[" + lo + "-" + hi + "])-(0[1-9]|1[0-2])-(0[1-9]|[12][0-9]|3[01])",
                Loose = "[0-9]{4}-[0-9]{2}-[0-9]{2}",
                Positive = () => year() + "-" + month() + "-" + day(),
                Negatives = new List<Func<string>>
                {
                    () => (baseYear + lo - 1) + "-" + month() + "-" + day(),
                    () => (baseYear + hi + 1) + "-" + month() + "-" + day(),
                    () => year() + "-13-" + day(),
                    () => year() + "-00-" + day(),
                    () => year() + "-" + month() + "-32",
                    () => year() + "-" + month() + "-00",
                    () => year() + "-" + r.Range(1, 9) + "-" + day(),
                    () => year() + "/" + month() + "/" + day()
                }
            };
        }

        private static RegexSpec HexColor(SeededRandom r)
        {
            int caseMode = r.Next(3);
            int lenMode = r.Next(3);
            List<int> lengths = lenMode == 0 ? new List<int> { 6 } : lenMode == 1 ? new List<int> { 3, 6 } : new List<int> { 6, 8 };
            string hexLower = "0123456789abcdef";
            string hexUpper = "0123456789ABCDEF";
            string hexAny = "0123456789abcdefABCDEF";
            string alphabet = caseMode == 0 ? hexLower : caseMode == 1 ? hexUpper : hexAny;
            string cls = caseMode == 0 ? "[0-9a-f]" : caseMode == 1 ? "[0-9A-F]" : "[0-9a-fA-F]";
            List<int> wrongLengths = new List<int> { 3, 4, 5, 7, 8, 9 }.Where(n => !lengths.Contains(n)).ToList();
            Func<string> body = () => Chars(r, alphabet, r.Pick(lengths));
            string caseText = caseMode == 0 ? "lowercase hex digits (0-9, a-f)" : caseMode == 1 ? "uppercase hex digits (0-9, A-F)" : "hex digits in either case (0-9, a-f, A-F)";
            string lenText = lenMode == 0 ? "exactly 6" : lenMode == 1 ? "exactly 3 or exactly 6" : "exactly 6 or exactly 8";
            List<Func<string>> negatives = new List<Func<string>>
            {
                () => body(),
                () => "#" + Chars(r, alphabet, r.Pick(wrongLengths)),
                () => { string b = body(); return "#" + ReplaceAt(b, r.Next(b.Length), "ghkmxz"[r.Next(6)]); },
                () => "##" + body()
            };
            if (caseMode != 2)
            {
                string wrongCase = caseMode == 0 ? "ABCDEF" : "abcdef";
                negatives.Add(() => { string b = body(); return "#" + ReplaceAt(b, r.Next(b.Length), wrongCase[r.Next(6)]); });
            }
            return new RegexSpec
            {
                Family = "hexColor",
                Description = "a CSS hex color: a # followed by " + lenText + " " + caseText,
                Reference = "#(" + String.Join("|", lengths.Select(n => cls + "{" + n + "}")) + ")",
                Loose = "#[0-9a-fA-F]+",
                Positive = () => "#" + body(),
                Negatives = negatives
            };
        }

        private static RegexSpec SemVer(SeededRandom r)
        {
            int prefix = r.Next(3);
            bool pre = r.Next(2) == 0;
            string[] tags = new string[] { "alpha", "beta", "rc" };
            Func<string> num = () => r.Next(5) == 0 ? "0" : r.Range(1, 30).ToString(System.Globalization.CultureInfo.InvariantCulture);
            Func<string> core = () => num() + "." + num() + "." + num();
            Func<string> v = () => prefix == 1 ? "v" : prefix == 2 && r.Next(2) == 0 ? "v" : "";
            Func<string> preTag = () => "-" + tags[r.Next(3)] + "." + num();
            string n = "(0|[1-9][0-9]*)";
            string prefixRe = prefix == 0 ? "" : prefix == 1 ? "v" : "v?";
            string prefixText = prefix == 0 ? "with no prefix" : prefix == 1 ? "always prefixed with a lowercase v" : "optionally prefixed with a lowercase v";
            List<Func<string>> negatives = new List<Func<string>>
            {
                () => v() + "0" + r.Range(1, 9) + "." + num() + "." + num(),
                () => v() + num() + "." + num(),
                () => v() + core() + "." + num(),
                () => v() + num() + ".." + num(),
                prefix == 0 ? () => "v" + core() : prefix == 1 ? () => core() : () => "V" + core()
            };
            if (pre)
            {
                negatives.Add(() => v() + core() + "-gamma." + num());
                negatives.Add(() => v() + core() + "-" + tags[r.Next(3)]);
            }
            else negatives.Add(() => v() + core() + preTag());
            return new RegexSpec
            {
                Family = "semver",
                Description = "a version MAJOR.MINOR.PATCH, " + prefixText + ", where each part is 0 or a number without leading zeros" +
                    (pre ? ", optionally followed by a pre-release tag: a hyphen, one of alpha, beta or rc, a dot and a number (0 or without leading zeros), as in -rc.2" : ", with nothing after the patch number"),
                Reference = prefixRe + n + "\\." + n + "\\." + n + (pre ? "(-(alpha|beta|rc)\\." + n + ")?" : ""),
                Loose = "v?[0-9]+\\.[0-9]+\\.[0-9]+(-[a-z]+\\.[0-9]+)?",
                Positive = () => v() + core() + (pre && r.Next(2) == 0 ? preTag() : ""),
                Negatives = negatives
            };
        }

        private static RegexSpec Email(SeededRandom r)
        {
            string label = r.Pick(_Labels);
            string tld = r.Pick(_Tlds);
            string domain = label + "." + tld;
            string otherLabel = r.Pick(_Labels.Where(x => x != label).ToList());
            string localChars = _Lower + _Digits;
            Func<string> part = () => Chars(r, localChars, r.Range(2, 8));
            Func<string> local = () =>
            {
                int parts = r.Range(1, 3);
                List<string> p = new List<string>();
                for (int i = 0; i < parts; i++) p.Add(part());
                return String.Join(".", p);
            };
            return new RegexSpec
            {
                Family = "email",
                Description = "an email address at exactly the domain " + domain + ": a local part of lowercase letters and digits, optionally split into parts by single dots (no leading, trailing or doubled dots), then @" + domain,
                Reference = "[a-z0-9]+(\\.[a-z0-9]+)*@" + label + "\\." + tld,
                Loose = ".+@" + label + "." + tld,
                Positive = () => local() + "@" + domain,
                Negatives = new List<Func<string>>
                {
                    () => local() + "@" + otherLabel + "." + tld,
                    () => local() + "@mail." + domain,
                    () => local() + "@" + label + "x" + tld,
                    () => { string s = part(); return ReplaceAt(s, 0, _Upper[r.Next(26)]) + "@" + domain; },
                    () => "." + part() + "@" + domain,
                    () => part() + ".." + part() + "@" + domain,
                    () => part() + ".@" + domain,
                    () => "@" + domain,
                    () => part() + "_" + part() + "@" + domain
                }
            };
        }

        private static RegexSpec Time(SeededRandom r)
        {
            int seconds = r.Next(3);
            Func<string> hh = () => Two(r.Range(0, 23));
            Func<string> mm = () => Two(r.Range(0, 59));
            Func<string> secs = () => seconds == 1 ? ":" + mm() : seconds == 2 && r.Next(2) == 0 ? ":" + mm() : "";
            string tail = seconds == 0 ? "" : seconds == 1 ? ":[0-5][0-9]" : "(:[0-5][0-9])?";
            string secondsText = seconds == 0 ? ", with no seconds" : seconds == 1 ? ", always followed by :SS seconds from 00 to 59" : ", optionally followed by :SS seconds from 00 to 59";
            List<Func<string>> negatives = new List<Func<string>>
            {
                () => "24:" + mm() + secs(),
                () => r.Range(25, 99) + ":" + mm() + secs(),
                () => r.Range(0, 9) + ":" + mm() + secs(),
                () => hh() + ":" + r.Range(60, 99) + secs(),
                () => hh() + ":" + r.Range(0, 9) + secs(),
                () => hh() + mm() + secs()
            };
            if (seconds == 0) negatives.Add(() => hh() + ":" + mm() + ":" + mm());
            else if (seconds == 1) negatives.Add(() => hh() + ":" + mm());
            else negatives.Add(() => hh() + ":" + mm() + ":" + r.Range(60, 99));
            return new RegexSpec
            {
                Family = "time",
                Description = "a 24-hour time HH:MM with a two-digit hour from 00 to 23 and two-digit minutes from 00 to 59" + secondsText,
                Reference = "([01][0-9]|2[0-3]):[0-5][0-9]" + tail,
                Loose = "[0-9]{1,2}:[0-9]{2}(:[0-9]{2})?",
                Positive = () => hh() + ":" + mm() + secs(),
                Negatives = negatives
            };
        }

        private static RegexSpec Sku(SeededRandom r)
        {
            List<string> codes = r.Sample(_Codes, 3);
            string otherCode = r.Pick(_Codes.Where(c => !codes.Contains(c)).ToList());
            int min = r.Range(2, 4);
            int max = r.Range(min + 1, 6);
            bool suffix = r.Next(2) == 0;
            Func<string> digits = () => Chars(r, _Digits, r.Range(min, max));
            Func<string> code = () => r.Pick(codes);
            List<Func<string>> negatives = new List<Func<string>>
            {
                () => otherCode + "-" + digits(),
                () => code().ToLowerInvariant() + "-" + digits(),
                () => code() + "-" + Chars(r, _Digits, min - 1),
                () => code() + "-" + Chars(r, _Digits, max + 1),
                () => code() + digits(),
                () => code() + "-" + ReplaceAt(digits(), 0, _Upper[r.Next(26)])
            };
            if (suffix) negatives.Add(() => code() + "-" + digits() + Chars(r, _Upper, 2));
            else negatives.Add(() => code() + "-" + digits() + Chars(r, _Upper, 1));
            return new RegexSpec
            {
                Family = "sku",
                Description = "a stock code: one of the prefixes " + codes[0] + ", " + codes[1] + " or " + codes[2] + ", a hyphen, then " + min + " to " + max + " digits" +
                    (suffix ? ", optionally followed by one uppercase letter" : ", with nothing after the digits"),
                Reference = "(" + String.Join("|", codes) + ")-[0-9]{" + min + "," + max + "}" + (suffix ? "[A-Z]?" : ""),
                Loose = "[A-Z]{3}-[0-9]+[A-Z]?",
                Positive = () => code() + "-" + digits() + (suffix && r.Next(2) == 0 ? Chars(r, _Upper, 1) : ""),
                Negatives = negatives
            };
        }
    }
}
