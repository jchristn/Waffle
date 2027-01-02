namespace Test.Shared.GeneratorsGrounding
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Works out the answers of the grounding templates about sources from the prompt alone.
    /// </summary>
    internal static class SourceReader
    {
        /// <summary>
        /// The sources that support each claim, as "1,4", or NONE.
        /// </summary>
        internal static List<string> Attribution(string prompt)
        {
            List<string> ret = new List<string>();
            string[] words = new string[] { "keeps backups", "single uploads", "free trial", "replies within", "contract for", "requests per minute", "access logs" };
            string[] sentences = new string[] { "Backups are kept", "A single upload", "The free trial", "Support replies", "A contract includes", "Each key may", "Access logs" };
            List<Match> sources = GroundCases.All(prompt, @"^\[Source (\d+)\] [\w ]+, (.+?) versions? ([\d and]+), ([A-Za-z and,]+)\. (.*)$");
            foreach (Match claim in GroundCases.All(GroundCases.One(prompt, "makes these claims:\n(.*?)\n\n").Groups[1].Value, @"^\d+\. (.+?) for customers in (\w+)(?: on the (\w+) plan)?\.$"))
            {
                string text = claim.Groups[1].Value;
                int setting = Array.FindIndex(words, w => text.Contains(w, StringComparison.Ordinal));
                // The product and its version stand together, and the figure is the other number.
                Match product = GroundCases.One(text, @"([A-Z]\w+(?: [A-Z]\w+)+) (\d+)");
                string figure = GroundCases.One(text.Remove(product.Index, product.Length), @"(\d+)").Groups[1].Value;
                string name = Regex.Replace(product.Groups[1].Value, "^(Support for|A contract for|Each key of) ", "");
                List<string> right = new List<string>();
                foreach (Match s in sources)
                {
                    if (s.Groups[2].Value != name || !s.Groups[3].Value.Split(" and ").Contains(product.Groups[2].Value) || !Regex.Split(s.Groups[4].Value, ", | and ").Contains(claim.Groups[2].Value)) continue;
                    Match stated = Regex.Match(s.Groups[5].Value, Regex.Escape(sentences[setting]) + @"\D*(\d+)[^.]*\.(?: On the monthly plan, it is (\d+))?");
                    if (!stated.Success) continue;
                    bool monthly = stated.Groups[2].Success;
                    if (monthly && !claim.Groups[3].Success) throw new InvalidOperationException("an open claim: " + claim.Value);
                    if ((monthly && claim.Groups[3].Value == "monthly" ? stated.Groups[2].Value : stated.Groups[1].Value) == figure) right.Add(s.Groups[1].Value);
                }
                ret.Add(right.Count > 0 ? String.Join(",", right) : "NONE");
            }
            return ret;
        }

        /// <summary>
        /// The values that apply on the day of the question.
        /// </summary>
        internal static List<string> Amendment(string prompt)
        {
            Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, int> original = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Match s in GroundCases.All(prompt, @"^Section (\d+)\. ([^:]+): (\d+) [^.\d]*?(?:, (\d+) [^.]*)?\.$"))
            {
                names[s.Groups[2].Value.ToLowerInvariant()] = s.Groups[1].Value;
                original[s.Groups[1].Value + "a"] = GroundCases.Int(s.Groups[3].Value);
                original[s.Groups[1].Value + "s"] = GroundCases.Int(s.Groups[4].Success ? s.Groups[4].Value : s.Groups[3].Value);
            }
            DateOnly day = Date(GroundCases.One(prompt, @"What applies on ([\d-]+)\?").Groups[1].Value);
            List<Match> amendments = GroundCases.All(prompt, @"^Amendment (\d+)\. Starts on ([\d-]+)(?: and ends on ([\d-]+))?\. (.+)$").OrderByDescending(m => GroundCases.Int(m.Groups[1].Value)).ToList();
            // From the last amendment to the first: what is in force strikes out the ones that it withdraws.
            HashSet<string> withdrawn = new HashSet<string>(StringComparer.Ordinal);
            List<Match> now = new List<Match>();
            foreach (Match a in amendments)
            {
                if (withdrawn.Contains(a.Groups[1].Value) || Date(a.Groups[2].Value) > day || (a.Groups[3].Success && Date(a.Groups[3].Value) < day)) continue;
                now.Add(a);
                foreach (Match w in GroundCases.All(a.Groups[4].Value, @"Amendment (\d+) is withdrawn")) withdrawn.Add(w.Groups[1].Value);
            }
            Dictionary<string, int> values = new Dictionary<string, int>(original, StringComparer.Ordinal);
            foreach (Match a in now.OrderBy(a => a.Groups[2].Value, StringComparer.Ordinal))
                foreach (Match c in GroundCases.All(a.Groups[4].Value, @"Section (\d+)(?: (applies again)|: the [^.]*?(is|goes up by|goes down by) (\d+))[^.]*\."))
                {
                    bool adults = c.Value.Contains("for adults", StringComparison.Ordinal);
                    bool students = c.Value.Contains("for students", StringComparison.Ordinal);
                    foreach (string who in new string[] { "a", "s" })
                    {
                        if (adults != students && who == (adults ? "s" : "a")) continue;
                        string key = c.Groups[1].Value + who;
                        int amount = c.Groups[2].Success ? 0 : GroundCases.Int(c.Groups[4].Value);
                        values[key] = c.Groups[2].Success ? original[key] : c.Groups[3].Value == "is" ? amount : values[key] + (c.Groups[3].Value == "goes up by" ? amount : -amount);
                    }
                }
            return GroundCases.All(prompt, @"^\d+\. The (.+?)(?: for (adults|students))?, in [a-z ]+$").Select(q => values[names[q.Groups[1].Value] + (q.Groups[2].Value == "students" ? "s" : "a")].ToString(CultureInfo.InvariantCulture)).ToList();
        }

        /// <summary>
        /// The terms that apply to each purchase.
        /// </summary>
        internal static List<string> Retrieval(string prompt)
        {
            List<string> ret = new List<string>();
            List<string> pieces = GroundCases.All(prompt, @"^\[\d+\] (.+)$").Select(m => m.Groups[1].Value).ToList();
            foreach (Match q in GroundCases.All(prompt, @"of the model (.+?) in (\w+) (?:on|in) ([\d-]+)\. (.+)$"))
            {
                string model = q.Groups[1].Value;
                string region = q.Groups[2].Value;
                string when = q.Groups[3].Value;
                string term = q.Groups[4].Value.Contains("warranty", StringComparison.Ordinal) ? @"warranty of (\d+)" : q.Groups[4].Value.Contains("returned", StringComparison.Ordinal) ? @"returns within (\d+)" : @"repairs within (\d+)";
                string? direct = pieces.SingleOrDefault(p => p.StartsWith("Service terms. " + model + ", " + region + ", purchases in " + when + ":", StringComparison.Ordinal));
                if (direct != null)
                {
                    ret.Add(GroundCases.One(direct, term).Groups[1].Value);
                    continue;
                }
                string list = Valid(pieces.Where(p => p.StartsWith("Model list", StringComparison.Ordinal)), when);
                string letter = GroundCases.One(list + ".", @"Class (\w): (?:[\w ]+, )*" + Regex.Escape(model) + "[,.]").Groups[1].Value;
                string terms = Valid(pieces.Where(p => p.StartsWith("Service terms", StringComparison.Ordinal) && p.Contains(" for " + region + ", ", StringComparison.Ordinal)), when);
                string name = GroundCases.One(terms, @"^Service terms (\S+)").Groups[1].Value;
                string? correction = pieces.SingleOrDefault(p => p.StartsWith("Correction to service terms " + name + " for " + region + ", class " + letter + ".", StringComparison.Ordinal) && Regex.IsMatch(p, term));
                ret.Add(GroundCases.One(correction ?? terms.Substring(terms.IndexOf("Class " + letter + ":", StringComparison.Ordinal)), term).Groups[1].Value);
            }
            return ret;
        }

        /// <summary>
        /// Value, number of the source that applies, and whether the sources disagree.
        /// </summary>
        internal static List<string> Conflict(string prompt)
        {
            string asked = GroundCases.One(prompt, @"Question: What is the (.+?)\?").Groups[1].Value;
            List<Match> sources = GroundCases.All(prompt, @"^\[(\d+)\] (.+?), DOC-(\d+), ([\d-]+)(, draft)?(?:\. Replaces DOC-(\d+))?\.\nThe (.+) is (\d+)[^.]*\.$");
            HashSet<string> replaced = sources.Where(s => !s.Groups[5].Success && s.Groups[6].Success).Select(s => s.Groups[6].Value).ToHashSet(StringComparer.Ordinal);
            List<Match> about = sources.Where(s => s.Groups[7].Value == asked).ToList();
            List<Match> left = about.Where(s => !s.Groups[5].Success && !replaced.Contains(s.Groups[3].Value)).ToList();
            List<Match> official = left.Where(s => !Regex.IsMatch(s.Groups[2].Value, "^(Forum|Blog|Community)")).ToList();
            Match best = (official.Count > 0 ? official : left).OrderByDescending(s => s.Groups[4].Value, StringComparer.Ordinal).First();
            return new List<string> { best.Groups[8].Value, best.Groups[1].Value, about.Select(s => s.Groups[8].Value).Distinct().Count() > 1 ? "YES" : "NO" };
        }

        /// <summary>
        /// The path that the question asks for.
        /// </summary>
        internal static string Path(string prompt, string job)
        {
            List<string> listing = prompt.Split("\n\n")[1].Split('\n').ToList();
            int version = GroundCases.Int(GroundCases.One(prompt, @"Which file .+? in version (\d+)\?").Groups[1].Value);
            string file = job;
            Match country = Regex.Match(prompt, @"Which file .+? for a customer in (\w+) in version");
            string folder = country.Success ? GroundCases.One(prompt, @"(\w\w) for " + country.Groups[1].Value + "[,.]").Groups[1].Value : "";
            for (int v = version; v > 0; v--)
            {
                if (folder.Length > 0 && listing.Contains("src/v" + v + "/" + folder + "/" + file)) return "src/v" + v + "/" + folder + "/" + file;
                if (listing.Contains("src/v" + v + "/" + file)) return "src/v" + v + "/" + file;
            }
            return "none";
        }

        private static string Valid(IEnumerable<string> pieces, string when)
        {
            List<string> all = pieces.ToList();
            string? year = all.SingleOrDefault(p => p.Contains("for purchases in " + when + ".", StringComparison.Ordinal));
            return year ?? all.Where(p => String.CompareOrdinal(GroundCases.One(p, @"for purchases from ([\d-]+)").Groups[1].Value, when) <= 0).OrderByDescending(p => GroundCases.One(p, @"from ([\d-]+)").Groups[1].Value, StringComparer.Ordinal).First();
        }

        private static DateOnly Date(string text)
        {
            return DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
    }
}
