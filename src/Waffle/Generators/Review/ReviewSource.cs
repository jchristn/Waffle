namespace Waffle.Generators.Review
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;

    /// <summary>
    /// Turns marked source (see ReviewSnippet) into the lines of a changed file and seeds defects into it. Thread safe
    /// (stateless).
    /// </summary>
    public static class ReviewSource
    {
        /// <summary>
        /// Read marked source.
        /// </summary>
        /// <param name="source">Marked source with every name filled in. Not null.</param>
        /// <param name="helpers">For each "~" line in order, the text to put there; missing or empty entries add nothing. Not null.</param>
        /// <returns>Lines.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="FormatException">A line has no mark or an unknown one.</exception>
        public static List<ReviewLine> Parse(string source, IReadOnlyList<string> helpers)
        {
            ArgumentNullException.ThrowIfNull(source);
            Guard.NoNulls(helpers, nameof(helpers));
            List<ReviewLine> ret = new List<ReviewLine>();
            int slot = 0;
            foreach (string raw in source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
            {
                int bar = raw.IndexOf('|');
                if (bar < 1) throw new FormatException("The marked line '" + raw + "' has no mark.");
                string text = raw.Substring(bar + 1);
                string region = raw.Substring(1, bar - 1).Trim();
                switch (raw[0])
                {
                    case ' ':
                        ret.Add(new ReviewLine { Text = text });
                        break;
                    case '+':
                        ret.Add(new ReviewLine { Kind = ReviewLineEnum.Added, Text = text, Region = region });
                        break;
                    case '-':
                        ret.Add(new ReviewLine { Kind = ReviewLineEnum.Removed, Text = text });
                        break;
                    case '~':
                        if (slot < helpers.Count && helpers[slot].Length > 0) ret.AddRange(helpers[slot].Split('\n').Select(l => new ReviewLine { Text = l }));
                        slot++;
                        break;
                    default:
                        throw new FormatException("The marked line '" + raw + "' has an unknown mark.");
                }
            }
            return ret;
        }

        /// <summary>
        /// Seed defects into a file. Their regions must not overlap.
        /// </summary>
        /// <param name="file">File; its lines are replaced. Not null.</param>
        /// <param name="defects">Defects with every name filled in. Not null.</param>
        /// <returns>One seed per defect, with its locations after the change.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="InvalidOperationException">A region does not exist, or two defects change the same one.</exception>
        public static List<ReviewSeed> Seed(ReviewFile file, IReadOnlyList<ReviewDefect> defects)
        {
            ArgumentNullException.ThrowIfNull(file);
            Guard.NoNulls(defects, nameof(defects));
            Dictionary<string, string> edits = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (ReviewDefect d in defects)
                foreach (KeyValuePair<string, string> e in d.Edits)
                {
                    if (!file.Lines.Any(l => l.Region == e.Key)) throw new InvalidOperationException("Defect '" + d.Id + "' changes the region '" + e.Key + "', which " + file.Path + " does not have.");
                    if (!edits.TryAdd(e.Key, e.Value)) throw new InvalidOperationException("Two defects change the region '" + e.Key + "' of " + file.Path + ".");
                }

            Dictionary<string, int> removedAt = new Dictionary<string, int>(StringComparer.Ordinal);
            List<ReviewLine> lines = new List<ReviewLine>();
            HashSet<string> done = new HashSet<string>(StringComparer.Ordinal);
            foreach (ReviewLine line in file.Lines)
            {
                string? text;
                if (line.Region.Length == 0 || !edits.TryGetValue(line.Region, out text))
                {
                    lines.Add(line);
                    continue;
                }
                if (!done.Add(line.Region)) continue;
                if (text.Length == 0) removedAt[line.Region] = lines.Count;
                else lines.AddRange(text.Split('\n').Select(l => new ReviewLine { Kind = ReviewLineEnum.Added, Region = line.Region, Text = l }));
            }
            file.Lines = lines = Shortest(lines, removedAt);

            List<ReviewSeed> ret = new List<ReviewSeed>();
            foreach (ReviewDefect d in defects)
            {
                ReviewSeed seed = new ReviewSeed { Description = d.Description };
                seed.Item.Id = d.Id;
                seed.Item.Description = d.Description;
                seed.Item.Keywords = d.Keywords.ToList();
                seed.Item.PlaceKeywords = ReviewPlaceWords.For(d.Id);
                seed.Item.Locations = new List<SeededLocation>();
                foreach (string region in d.Edits.Keys.Concat(d.Also).Distinct())
                {
                    int gap;
                    if (removedAt.TryGetValue(region, out gap))
                    {
                        // Something is missing here: the lines on both sides of the gap are the place.
                        int last = Math.Max(1, file.After().Count);
                        int next = gap < lines.Count ? file.NumberAfter(gap) : last + 1;
                        seed.Item.Locations.Add(new SeededLocation { File = file.Path, StartLine = Math.Max(1, next - 1), EndLine = Math.Min(next, last) });
                        continue;
                    }
                    List<int> at = Enumerable.Range(0, lines.Count).Where(i => lines[i].Region == region).Select(file.NumberAfter).ToList();
                    if (at.Count > 0) seed.Item.Locations.Add(new SeededLocation { File = file.Path, StartLine = at[0], EndLine = at[at.Count - 1] });
                }
                ret.Add(seed);
            }
            return ret;
        }

        // A line that is removed and added again unchanged is not a change. Within each run of changed lines the longest
        // common part becomes context, as a diff tool would show it.
        private static List<ReviewLine> Shortest(List<ReviewLine> lines, Dictionary<string, int> removedAt)
        {
            List<ReviewLine> ret = new List<ReviewLine>();
            Dictionary<string, int> moved = new Dictionary<string, int>(StringComparer.Ordinal);
            int at = 0;
            while (at < lines.Count)
            {
                int end = at;
                while (end < lines.Count && lines[end].Kind != ReviewLineEnum.Context) end++;
                if (end == at)
                {
                    foreach (string region in removedAt.Keys.Where(k => removedAt[k] == at)) moved[region] = ret.Count;
                    ret.Add(lines[at++]);
                    continue;
                }
                List<ReviewLine> run = lines.GetRange(at, end - at);
                List<ReviewLine> old = run.Where(l => l.Kind == ReviewLineEnum.Removed).ToList();
                List<ReviewLine> added = run.Where(l => l.Kind == ReviewLineEnum.Added).ToList();
                if (old.Count > 0 && added.Count > 0) run = Merge(old, added);
                else foreach (string region in removedAt.Keys.Where(k => removedAt[k] >= at && removedAt[k] < end)) moved[region] = ret.Count + removedAt[region] - at;
                if (old.Count > 0 && removedAt.Values.Any(v => v >= at && v < end)) throw new InvalidOperationException("A defect that removes lines cannot sit among lines the change replaces.");
                ret.AddRange(run);
                at = end;
            }
            foreach (string region in removedAt.Keys.Where(k => removedAt[k] == lines.Count)) moved[region] = ret.Count;
            foreach (KeyValuePair<string, int> m in moved) removedAt[m.Key] = m.Value;
            return ret;
        }

        private static List<ReviewLine> Merge(List<ReviewLine> old, List<ReviewLine> added)
        {
            int[,] common = new int[old.Count + 1, added.Count + 1];
            for (int i = old.Count - 1; i >= 0; i--)
                for (int j = added.Count - 1; j >= 0; j--)
                    common[i, j] = old[i].Text == added[j].Text ? common[i + 1, j + 1] + 1 : Math.Max(common[i + 1, j], common[i, j + 1]);
            List<ReviewLine> ret = new List<ReviewLine>();
            List<ReviewLine> pending = new List<ReviewLine>();
            int a = 0;
            int b = 0;
            while (a < old.Count || b < added.Count)
            {
                if (a < old.Count && b < added.Count && old[a].Text == added[b].Text)
                {
                    ret.AddRange(pending);
                    pending.Clear();
                    ret.Add(new ReviewLine { Text = added[b].Text, Region = added[b].Region });
                    a++;
                    b++;
                }
                else if (b >= added.Count || (a < old.Count && common[a + 1, b] >= common[a, b + 1])) ret.Add(old[a++]);
                else pending.Add(added[b++]);
            }
            ret.AddRange(pending);
            return ret;
        }
    }
}
