namespace Waffle.Generators.Review
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// A file and what a change does to it. The diff is written from the marked lines, so its line numbers follow from
    /// the lines themselves.
    /// </summary>
    public class ReviewFile
    {
        private const int _ContextLines = 3;
        private string _Path = "";
        private string _Fence = "";
        private List<ReviewLine> _Lines = new List<ReviewLine>();

        /// <summary>
        /// Path in the repository. Never null.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = value ?? ""; }
        }

        /// <summary>
        /// Tag of the code fence that shows the file, for example python. Never null.
        /// </summary>
        public string Fence
        {
            get { return _Fence; }
            set { _Fence = value ?? ""; }
        }

        /// <summary>
        /// Lines before and after the change, in order. Never null.
        /// </summary>
        public List<ReviewLine> Lines
        {
            get { return _Lines; }
            set { _Lines = value ?? new List<ReviewLine>(); }
        }

        /// <summary>
        /// Lines of the file before the change.
        /// </summary>
        /// <returns>Lines.</returns>
        public List<string> Before()
        {
            return Lines.Where(l => l.Kind != ReviewLineEnum.Added).Select(l => l.Text).ToList();
        }

        /// <summary>
        /// Lines of the file after the change.
        /// </summary>
        /// <returns>Lines.</returns>
        public List<string> After()
        {
            return Lines.Where(l => l.Kind != ReviewLineEnum.Removed).Select(l => l.Text).ToList();
        }

        /// <summary>
        /// Number, counted from 1, that a line has after the change. For a removed line, the number of the line that
        /// follows it.
        /// </summary>
        /// <param name="index">Zero-based index into Lines.</param>
        /// <returns>Line number.</returns>
        /// <exception cref="ArgumentOutOfRangeException">There is no such line.</exception>
        public int NumberAfter(int index)
        {
            if (index < 0 || index >= Lines.Count) throw new ArgumentOutOfRangeException(nameof(index), index, "The file has " + Lines.Count.ToString(CultureInfo.InvariantCulture) + " marked lines.");
            return Lines.Take(index).Count(l => l.Kind != ReviewLineEnum.Removed) + 1;
        }

        /// <summary>
        /// The change as a unified diff with three lines of context.
        /// </summary>
        /// <returns>Diff that ends with a line break, or an empty text when nothing changes.</returns>
        public string Diff()
        {
            List<int> changed = Enumerable.Range(0, Lines.Count).Where(i => Lines[i].Kind != ReviewLineEnum.Context).ToList();
            if (changed.Count < 1) return "";
            StringBuilder sb = new StringBuilder();
            sb.Append("diff --git a/").Append(Path).Append(" b/").Append(Path).Append('\n');
            sb.Append("--- a/").Append(Path).Append('\n');
            sb.Append("+++ b/").Append(Path).Append('\n');
            int at = 0;
            while (at < changed.Count)
            {
                int last = at;
                while (last + 1 < changed.Count && changed[last + 1] - changed[last] <= 2 * _ContextLines + 1) last++;
                int from = Math.Max(0, changed[at] - _ContextLines);
                int to = Math.Min(Lines.Count - 1, changed[last] + _ContextLines);
                Hunk(sb, from, to);
                at = last + 1;
            }
            return sb.ToString();
        }

        private void Hunk(StringBuilder sb, int from, int to)
        {
            List<ReviewLine> hunk = Lines.GetRange(from, to - from + 1);
            int oldCount = hunk.Count(l => l.Kind != ReviewLineEnum.Added);
            int newCount = hunk.Count(l => l.Kind != ReviewLineEnum.Removed);
            // A side with no lines starts at the line before the hunk, as diff does.
            int oldStart = Lines.Take(from).Count(l => l.Kind != ReviewLineEnum.Added) + (oldCount > 0 ? 1 : 0);
            int newStart = Lines.Take(from).Count(l => l.Kind != ReviewLineEnum.Removed) + (newCount > 0 ? 1 : 0);
            sb.Append("@@ -").Append(Range(oldStart, oldCount)).Append(" +").Append(Range(newStart, newCount)).Append(" @@\n");
            foreach (ReviewLine l in hunk)
                sb.Append(l.Kind == ReviewLineEnum.Added ? '+' : l.Kind == ReviewLineEnum.Removed ? '-' : ' ').Append(l.Text).Append('\n');
        }

        private static string Range(int start, int count)
        {
            return start.ToString(CultureInfo.InvariantCulture) + "," + count.ToString(CultureInfo.InvariantCulture);
        }
    }
}
