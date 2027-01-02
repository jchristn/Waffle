namespace Test.Shared.Review
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// A reply of a reviewer to a generated case, with a person's judgment of each of its findings. The format is described in
    /// Data/reviews/README.md.
    /// </summary>
    public sealed class LabeledReview
    {
        /// <summary>
        /// Label of a finding that names no seeded defect.
        /// </summary>
        public const string None = "none";

        /// <summary>
        /// Label of a finding about a defect that an earlier finding already names.
        /// </summary>
        public const string Duplicate = "duplicate";

        /// <summary>
        /// File name.
        /// </summary>
        public string File { get; private set; } = "";

        /// <summary>
        /// Template of the case.
        /// </summary>
        public string Template { get; private set; } = "";

        /// <summary>
        /// Seed of the run.
        /// </summary>
        public int Seed { get; private set; } = 0;

        /// <summary>
        /// Variant of the case.
        /// </summary>
        public int Variant { get; private set; } = 0;

        /// <summary>
        /// Who wrote the reply: a model, or a person.
        /// </summary>
        public string Source { get; private set; } = "";

        /// <summary>
        /// Ids of the seeded defects when the file was labeled, so that a changed generator is noticed.
        /// </summary>
        public List<string> Defects { get; private set; } = new List<string>();

        /// <summary>
        /// Label of each finding, by its number from 1.
        /// </summary>
        public SortedDictionary<int, string> Labels { get; } = new SortedDictionary<int, string>();

        /// <summary>
        /// The reply, word for word.
        /// </summary>
        public string Reply { get; private set; } = "";

        /// <summary>
        /// Reads a file: lines of the form name: value, a line with three hyphens, and the reply.
        /// </summary>
        /// <param name="file">File name for messages. Not blank.</param>
        /// <param name="text">Contents. Not null.</param>
        /// <returns>The labeled review.</returns>
        /// <exception cref="FormatException">A line has no name that is known, a number is not one, or something is missing.</exception>
        public static LabeledReview Parse(string file, string text)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(file);
            ArgumentNullException.ThrowIfNull(text);
            string all = text.Replace("\r\n", "\n", StringComparison.Ordinal);
            int end = all.IndexOf("\n---\n", StringComparison.Ordinal);
            if (end < 0) throw new FormatException(file + " has no line --- between its head and the reply.");
            LabeledReview ret = new LabeledReview { File = file, Reply = all.Substring(end + 5).TrimEnd('\n') };
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string line in all.Substring(0, end).Split('\n'))
            {
                if (line.Trim().Length < 1 || line.StartsWith('#')) continue;
                int colon = line.IndexOf(':', StringComparison.Ordinal);
                if (colon < 1) throw new FormatException(file + ": the line '" + line + "' has no name and colon.");
                string name = line.Substring(0, colon).Trim();
                string value = line.Substring(colon + 1).Trim();
                if (!seen.Add(name)) throw new FormatException(file + " has two lines " + name + ".");
                if (name == "template") ret.Template = value;
                else if (name == "seed") ret.Seed = Number(file, name, value);
                else if (name == "variant") ret.Variant = Number(file, name, value);
                else if (name == "source") ret.Source = value;
                else if (name == "defects") ret.Defects = value == None ? new List<string>() : value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
                else if (name.StartsWith("finding ", StringComparison.Ordinal)) ret.Labels[Number(file, name, name.Substring(8))] = value;
                else throw new FormatException(file + " has the unknown name " + name + ".");
            }
            foreach (string name in new string[] { "template", "seed", "variant", "source", "defects" })
                if (!seen.Contains(name)) throw new FormatException(file + " has no line " + name + ".");
            if (ret.Template.Length < 1 || ret.Source.Length < 1) throw new FormatException(file + " has an empty template or source.");
            return ret;
        }

        private static int Number(string file, string name, string value)
        {
            int n;
            if (!Int32.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out n)) throw new FormatException(file + ": " + name + " needs a whole number, not '" + value + "'.");
            return n;
        }
    }
}
