namespace Waffle.Generators.Grounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Grounding.Levels;
    using Waffle.Generators.Grounding.Sources;
    using Waffle.Generators.Grounding.Stated;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// grounding.attribution: four to eight sources about products with like names, and claims about them. Which source supports the whole
    /// claim, or does none? Levels 1 to 5 have more sources and claims, sources about several versions and regions, and other figures for one plan.
    /// </summary>
    public class AttributionGenerator : ICaseGenerator
    {
        private static readonly string[] _Families = new string[] { "Mosaic Storage", "Tessel Gateway", "Pylon Queue", "Verdant Mail", "Orrery Planner", "Cinder Metrics", "Lumen Sync", "Juniper Forms" };
        private static readonly string[] _Editions = new string[] { "", " Pro", " Lite" };
        private static readonly string[] _Regions = new string[] { "Europe", "Asia", "Africa", "Oceania" };
        private static readonly string[] _Headings = new string[] { "Data sheet", "Help page", "Price list", "Release notes", "Sales handbook", "Contract annex", "Partner guide", "Service description" };

        // Sources, claims, claims without a source, and settings that the sources are about.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 4, 2, 0, 3 }, new int[] { 5, 3, 1, 3 }, new int[] { 6, 4, 1, 3 }, new int[] { 7, 5, 2, 3 }, new int[] { 8, 6, 2, 3 } };

        /// <inheritdoc />
        public string Name
        {
            get { return "grounding.attribution"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, GroundKit.Highest);
            SeededRandom r = context.Random;
            int[] size = _Sizes[level - 1];
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                List<ClaimSource>? sources = Sources(r, level, size[0], size[3]);
                if (sources == null) continue;
                List<SourceClaim> claims = new List<SourceClaim>();
                List<int> near = new List<int>();
                for (int i = 0; i < 400 && claims.Count < size[1]; i++)
                {
                    int from = r.Next(sources.Count);
                    SourceClaim? claim = Claim(r, sources, from, claims.Count < size[2]);
                    if (claim == null || claims.Any(c => c.Write() == claim.Write())) continue;
                    claims.Add(claim);
                    near.Add(from);
                }
                if (claims.Count < size[1]) continue;
                // Claims without a source do not come first.
                List<int> order = r.Shuffle(Enumerable.Range(0, claims.Count));
                return new List<CaseInstance> { Case(context, level, sources, order.Select(i => claims[i]).ToList(), order.Select(i => near[i]).ToList()) };
            }
            throw new InvalidOperationException(Name + ": no sources found.");
        }

        private static CaseInstance Case(GeneratorContext context, int level, List<ClaimSource> sources, List<SourceClaim> claims, List<int> near)
        {
            List<StatedField> fields = new List<StatedField>();
            List<string> wrong = new List<string>();
            for (int i = 0; i < claims.Count; i++)
            {
                List<string> right = Enumerable.Range(0, sources.Count).Where(s => sources[s].Supports(claims[i])).Select(s => MixedCase.Int(s + 1)).ToList();
                fields.Add(new StatedField("CLAIM " + (i + 1), StatedField.Source, right.Count > 0 ? String.Join(",", right) : StatedField.None, new List<string>()));
                wrong.Add("[Source " + (right.Count > 0 ? right[0] : MixedCase.Int(near[i] + 1)) + "]");
            }
            if (fields.TrueForAll(f => f.Expected != StatedField.None)) wrong[0] = "[Source " + Enumerable.Range(1, sources.Count).First(s => !fields[0].Expected.Split(',').Contains(MixedCase.Int(s))) + "]";
            string user = String.Join("\n\n", sources.Select((s, i) => "[Source " + (i + 1) + "] " + s.Write()))
                + "\n\nThere are two plans, yearly and monthly. A figure holds for both plans, unless the same source gives another one for the monthly plan right after it. A source says nothing about products, versions and regions that it does not name."
                + "\n\nA draft makes these claims:\n" + String.Join("\n", claims.Select((c, i) => (i + 1) + ". " + c.Write()))
                + "\n\nFind the source for each claim. It has to support the whole claim: the product, the version, the region, the plan if the claim names one, and the figure. If several sources do, name any of them. End with one line for each claim, in the form CLAIM 1: [Source N], or CLAIM 1: NONE if no source supports the whole claim.";
            string reference = GroundKit.Reply(fields, f => f.Expected == StatedField.None ? f.Expected : "[Source " + f.Expected.Split(',')[0] + "]");
            CaseInstance c = GroundKit.Case(context, level, SourceConflictGenerator.System, user, reference, fields, GroundKit.Reply(fields, f => wrong[fields.IndexOf(f)]), null);
            c.Parameters["sources"] = MixedCase.Int(sources.Count);
            c.Parameters["claims"] = MixedCase.Int(claims.Count);
            return c;
        }

        private static List<ClaimSource>? Sources(SeededRandom r, int level, int count, int settings)
        {
            string family = r.Pick(_Families);
            List<string> products = r.Shuffle(_Editions).Take(level < 3 ? 3 : 2).Select(e => family + e).ToList();
            int version = r.Range(2, 6);
            List<string> regions = r.Sample(_Regions, level < 4 ? 2 : 3);
            List<string> headings = r.Sample(_Headings, count);
            List<int> about = r.Sample(Enumerable.Range(0, ClaimSource.Settings.Count).ToList(), settings);
            List<ClaimSource> ret = new List<ClaimSource>();
            for (int i = 0; i < 100 && ret.Count < count; i++)
            {
                int first = version + r.Next(3);
                List<int> versions = level > 2 && r.Next(3) == 0 && first < version + 2 ? new List<int> { first, first + 1 } : new List<int> { first };
                List<string> where = level > 3 && r.Next(3) == 0 ? r.Sample(regions, 2) : new List<string> { r.Pick(regions) };
                ClaimSource s = new ClaimSource(headings[ret.Count], r.Pick(products), versions, where);
                // Two sources about the same thing say the same, or one of them says nothing.
                List<ClaimSource> same = ret.Where(s.Overlaps).ToList();
                if (same.Exists(o => o.Versions.Count == s.Versions.Count && o.Regions.Count == s.Regions.Count)) continue;
                foreach (int setting in r.Sample(about, level < 3 ? 2 : r.Range(2, 3)))
                {
                    int low = Int32.Parse(ClaimSource.Settings[setting][3], System.Globalization.CultureInfo.InvariantCulture);
                    int high = Int32.Parse(ClaimSource.Settings[setting][4], System.Globalization.CultureInfo.InvariantCulture);
                    int[] figure = new int[] { r.Range(low, high), level > 2 && r.Next(2) == 0 ? r.Range(low, high) : 0 };
                    List<ClaimSource> known = same.Where(o => o.Figures.ContainsKey(setting)).ToList();
                    if (known.Count > 1) continue;
                    if (known.Count == 1) figure = known[0].Figures[setting];
                    if (figure[0] != figure[1]) s.Figures[setting] = figure;
                }
                if (s.Figures.Count > 1) ret.Add(s);
            }
            return ret.Count == count ? ret : null;
        }

        // A claim that a source supports, or one that differs from such a claim in one point and that none supports.
        private static SourceClaim? Claim(SeededRandom r, List<ClaimSource> sources, int from, bool unsupported)
        {
            ClaimSource s = sources[from];
            int setting = r.Pick(s.Figures.Keys.ToList());
            int[] figure = s.Figures[setting];
            string plan = figure[1] < 1 ? "" : r.Next(2) == 0 ? SourceClaim.Monthly : SourceClaim.Yearly;
            SourceClaim claim = new SourceClaim(s.Product, r.Pick(s.Versions), r.Pick(s.Regions), plan, setting, plan == SourceClaim.Monthly ? figure[1] : figure[0]);
            if (unsupported)
            {
                List<ClaimSource> others = sources.Where(o => o != s && o.Figures.ContainsKey(setting)).ToList();
                if (others.Count < 1) return null;
                ClaimSource o = r.Pick(others);
                switch (r.Next(4))
                {
                    case 0: claim = new SourceClaim(claim.Product, r.Pick(o.Versions), claim.Region, plan, setting, claim.Value); break;
                    case 1: claim = new SourceClaim(claim.Product, claim.Version, r.Pick(o.Regions), plan, setting, claim.Value); break;
                    case 2: claim = new SourceClaim(o.Product, claim.Version, claim.Region, plan, setting, claim.Value); break;
                    default: claim = new SourceClaim(claim.Product, claim.Version, claim.Region, plan, setting, plan.Length > 0 ? figure[plan == SourceClaim.Monthly ? 0 : 1] : o.Figures[setting][0]); break;
                }
            }
            // A claim that names no plan would be open where the plans differ.
            if (claim.Plan.Length < 1 && sources.Exists(o => o.Covers(claim) && o.Figures[setting][1] > 0)) return null;
            return sources.Exists(o => o.Supports(claim)) == unsupported ? null : claim;
        }
    }
}
