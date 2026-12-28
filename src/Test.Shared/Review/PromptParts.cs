namespace Test.Shared.Review
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// The parts of a review prompt, read from its text only, as a model sees them.
    /// </summary>
    public sealed class PromptParts
    {
        private Dictionary<string, List<string>> _Before = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private Dictionary<string, List<string>> _After = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private Dictionary<string, HashSet<int>> _Added = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);

        /// <summary>
        /// Files before the change, by path. Never null.
        /// </summary>
        public Dictionary<string, List<string>> Before
        {
            get { return _Before; }
            set { _Before = value ?? new Dictionary<string, List<string>>(StringComparer.Ordinal); }
        }

        /// <summary>
        /// Files after the change, made by applying the diff. Never null.
        /// </summary>
        public Dictionary<string, List<string>> After
        {
            get { return _After; }
            set { _After = value ?? new Dictionary<string, List<string>>(StringComparer.Ordinal); }
        }

        /// <summary>
        /// Numbers after the change of the lines at or next to a changed line, by path. Never null.
        /// </summary>
        public Dictionary<string, HashSet<int>> Added
        {
            get { return _Added; }
            set { _Added = value ?? new Dictionary<string, HashSet<int>>(StringComparer.Ordinal); }
        }

        /// <summary>
        /// Read a prompt and apply its diff.
        /// </summary>
        /// <param name="prompt">Prompt.</param>
        /// <returns>Parts.</returns>
        /// <exception cref="InvalidOperationException">The diff does not fit the files.</exception>
        public static PromptParts Read(string prompt)
        {
            ArgumentNullException.ThrowIfNull(prompt);
            PromptParts ret = new PromptParts();
            List<string> lines = prompt.Split('\n').ToList();
            int change = lines.IndexOf("## Change");
            int diffAt = lines.IndexOf("```diff");
            if (change < 0 || diffAt < change) throw new InvalidOperationException("The prompt has no diff.");
            for (int i = lines.IndexOf("## Files before the change") + 1; i < change; i++)
            {
                if (!lines[i].StartsWith('`') || lines[i].StartsWith("```", StringComparison.Ordinal)) continue;
                string path = lines[i].Trim('`');
                int open = i + 2;
                int close = lines.IndexOf("```", open);
                ret.Before.Add(path, lines.GetRange(open + 1, close - open - 1));
                i = close;
            }
            string diff = String.Join("\n", lines.GetRange(diffAt + 1, lines.IndexOf("```", diffAt) - diffAt - 1)) + "\n";
            Dictionary<string, List<string>> hunks = DiffReader.Files(diff);
            // A file without a diff is one that the change has to fit; there are two at most.
            if (!hunks.Keys.SequenceEqual(ret.Before.Keys.Where(hunks.ContainsKey)) || ret.Before.Count - hunks.Count > 2) throw new InvalidOperationException("The diff changes other files than the prompt shows.");
            foreach (KeyValuePair<string, List<string>> h in hunks)
            {
                ret.After.Add(h.Key, DiffReader.Apply(ret.Before[h.Key], h.Value));
                HashSet<int> near = new HashSet<int>();
                int number = 0;
                foreach (string l in h.Value)
                {
                    if (l.StartsWith("@@", StringComparison.Ordinal))
                    {
                        number = Int32.Parse(l.Substring(l.IndexOf('+') + 1).Split(',')[0], System.Globalization.CultureInfo.InvariantCulture) - 1;
                        continue;
                    }
                    if (l[0] != '-') number++;
                    if (l[0] == ' ') continue;
                    near.Add(number);
                    near.Add(number + 1);
                    if (l[0] == '+') near.Add(number - 1);
                }
                ret.Added.Add(h.Key, near);
            }
            return ret;
        }
    }
}
