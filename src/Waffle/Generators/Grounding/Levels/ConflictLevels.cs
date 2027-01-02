namespace Waffle.Generators.Grounding.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Grounding.Sources;
    using Waffle.Generators.Grounding.Stated;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// The levels 2 to 5 of grounding.conflict and grounding.agree: four to ten sources, of which some are drafts, replaced, from the community or about
    /// a product with a like name. The prompt says which source applies.
    /// </summary>
    internal static class ConflictLevels
    {
        private static readonly string[] _Official = new string[] { "Configuration reference", "Changelog", "Announcement of the product team", "Administration guide", "Service description" };
        private static readonly string[] _Community = new string[] { "Forum post", "Blog post", "Community wiki page" };

        // Sources, and how many of them are about the setting that is asked about.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 4, 2 }, new int[] { 5, 3 }, new int[] { 7, 5 }, new int[] { 10, 7 } };

        internal static CaseInstance Case(GeneratorContext context, bool conflict, int level, IReadOnlyList<string> products, IReadOnlyList<string> settings, Func<int, int> value, Func<int, int, string> quantity)
        {
            ArgumentNullException.ThrowIfNull(value);
            ArgumentNullException.ThrowIfNull(quantity);
            SeededRandom r = context.Random;
            int[] size = _Sizes[level - 2];
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                string product = r.Pick(products);
                string twin = product + r.Pick(new string[] { " Lite", " Pro", " Cloud" });
                if (r.Next(2) == 0)
                {
                    string other = product;
                    product = twin;
                    twin = other;
                }
                int setting = r.Next(settings.Count);
                int count = size[0];
                List<int> days = GroundKit.Days(r, 1, 1000, count);
                List<int> ids = r.Sample(Enumerable.Range(1100, 800).ToList(), count).OrderBy(i => i).ToList();
                List<int> two = new List<int> { value(setting), value(setting), value(setting) };
                HashSet<int> about = r.Sample(Enumerable.Range(0, count).ToList(), size[1]).ToHashSet();
                List<DatedSource> sources = new List<DatedSource>();
                for (int i = 0; i < count; i++)
                {
                    bool official = r.Next(3) > 0;
                    bool draft = official && r.Next(5) == 0;
                    // A document replaces an earlier one of the same kind.
                    List<DatedSource> before = sources.Where(s => s.Official == official && !sources.Exists(o => o.Replaces == s.Id)).ToList();
                    int replaces = level > 2 && official && before.Count > 0 && r.Next(3) == 0 ? r.Pick(before).Id : 0;
                    bool same = about.Contains(i);
                    int what = same || r.Next(2) == 0 ? setting : (setting + 1 + r.Next(settings.Count - 1)) % settings.Count;
                    bool right = same || what != setting;
                    int figure = same ? conflict ? r.Pick(two) : two[0] : value(what);
                    sources.Add(new DatedSource(ids[i], r.Pick(official ? _Official : _Community), official, draft, replaces, days[i], right ? product : twin, what, figure));
                }
                List<DatedSource> asked = sources.Where(s => s.Product == product && s.Setting == setting).ToList();
                DatedSource? best = Applies(sources, asked);
                if (best == null || asked.Count != size[1] || asked.Select(s => s.Value).Distinct().Count() > 1 != conflict) continue;
                // The source with the latest date is another one and says something else.
                DatedSource last = asked.OrderBy(s => s.Day).Last();
                if (conflict && level > 2 && last.Value == best.Value) continue;
                if (level > 2 && last == best) continue;
                // A source about the other product must not say the same by chance.
                if (sources.Exists(s => s.Setting == setting && s.Product == twin && s.Value == best.Value)) continue;
                int wrong = conflict ? (asked.Where(s => s.Value != best.Value).OrderBy(s => s.Day).Last().Value) : 0;
                return Write(context, conflict, level, product, setting, r.Range(2022, 2034), r.Shuffle(sources), best, wrong, settings, quantity);
            }
            throw new InvalidOperationException("grounding.conflict: no sources found.");
        }

        /// <summary>
        /// The source that applies by the rules in the prompt, or null.
        /// </summary>
        private static DatedSource? Applies(List<DatedSource> all, List<DatedSource> asked)
        {
            return asked.Where(s => !s.Draft && !all.Exists(o => o.Replaces == s.Id && !o.Draft)).OrderBy(s => s.Official ? 1 : 0).ThenBy(s => s.Day).LastOrDefault();
        }

        private static CaseInstance Write(GeneratorContext context, bool conflict, int level, string product, int setting, int year, List<DatedSource> sources, DatedSource best, int wrong, IReadOnlyList<string> settings, Func<int, int, string> quantity)
        {
            List<string> texts = sources.Select((s, i) => "[" + (i + 1) + "] " + s.Title + ", DOC-" + s.Id + ", " + GroundKit.Date(year, s.Day) + (s.Draft ? ", draft" : "") + (s.Replaces > 0 ? ". Replaces DOC-" + s.Replaces : "") + ".\n"
                + "The " + settings[s.Setting] + " of " + s.Product + " is " + quantity(s.Setting, s.Value) + ".").ToList();
            string what = "the " + settings[setting] + " of " + product;
            string user = "Sources:\n\n" + String.Join("\n\n", texts)
                + "\n\nWhich source applies:\n- A draft never applies.\n- A source that another one replaces does not apply, unless the other one is a draft.\n- Official sources come before those of the community, whatever their dates. Forum posts, blog posts and community wiki pages are from the community, and all others are official.\n- Of the sources that are left and speak of the same thing, the one with the latest date applies."
                + "\n\nQuestion: What is " + what + "?"
                + "\n\nAnswer from the sources. End with these three lines:\nANSWER: <number>\nSOURCE: <number in brackets of the source that applies>\nCONFLICT: YES if any two of the sources above, of whatever kind, give different values for " + what + ", otherwise NO";
            string index = MixedCase.Int(sources.IndexOf(best) + 1);
            List<StatedField> fields = new List<StatedField>
            {
                GroundKit.Number("ANSWER", best.Value),
                new StatedField("SOURCE", StatedField.Source, index, new List<string>()),
                new StatedField("CONFLICT", StatedField.Verdict, conflict ? "YES" : "NO", new List<string> { "disagree", "differ", "conflict", "/agree", "/same" })
            };
            string? stale = conflict ? "ANSWER: " + wrong + "\nSOURCE: " + (sources.FindIndex(s => s.Product == product && s.Setting == setting && s.Value == wrong) + 1) + "\nCONFLICT: NO" : null;
            CaseInstance c = GroundKit.Case(context, level, SourceConflictGenerator.System, user, GroundKit.Reply(fields, f => f.Expected), fields, stale, conflict ? null : "The sources do not settle this.\nANSWER: not stated\nSOURCE: none\nCONFLICT: YES");
            c.Parameters["fact"] = settings[setting];
            c.Parameters["sources"] = MixedCase.Int(sources.Count);
            return c;
        }
    }
}
