namespace Waffle.Generators.Grounding.Stated
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Exceptions;

    /// <summary>
    /// One line that a reply has to give: its tag, what kind of value it holds, the right value, and the values it can hold.
    /// </summary>
    internal sealed class StatedField
    {
        internal const string Number = "number";
        internal const string Name = "name";
        internal const string Path = "path";
        internal const string Source = "source";
        internal const string Verdict = "verdict";

        /// <summary>
        /// Expected value of a question that the source does not settle.
        /// </summary>
        internal const string NotStated = "NOT STATED";

        /// <summary>
        /// Expected value of a claim that no source supports.
        /// </summary>
        internal const string None = "NONE";

        private static readonly string[] _Kinds = new string[] { Number, Name, Path, Source, Verdict };

        internal string Tag { get; }

        internal string Kind { get; }

        internal string Expected { get; }

        internal IReadOnlyList<string> Options { get; }

        internal StatedField(string tag, string kind, string expected, IEnumerable<string> options)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(tag);
            ArgumentException.ThrowIfNullOrWhiteSpace(kind);
            ArgumentException.ThrowIfNullOrWhiteSpace(expected);
            Tag = tag;
            Kind = kind;
            Expected = expected;
            Options = Guard.NoNulls(options, nameof(options)).ToList();
        }

        /// <summary>
        /// Read the fields of a check, one on each line: tag, kind, expected value and options, separated by |, and the options by ;.
        /// </summary>
        internal static List<StatedField> Read(string text, string check)
        {
            ArgumentNullException.ThrowIfNull(text);
            List<StatedField> ret = new List<StatedField>();
            foreach (string line in text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                string[] parts = line.Split('|', StringSplitOptions.TrimEntries);
                if (parts.Length < 3 || parts.Length > 4 || parts.Take(3).Any(p => p.Length < 1)) throw new GraderException("statedLines check '" + check + "' has the field '" + line + "'. It must be TAG|kind|expected or TAG|kind|expected|options.");
                if (!_Kinds.Contains(parts[1], StringComparer.Ordinal)) throw new GraderException("statedLines check '" + check + "' has the unknown kind '" + parts[1] + "'. Valid kinds: " + String.Join(", ", _Kinds) + ".");
                List<string> options = parts.Length < 4 ? new List<string>() : parts[3].Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
                if (parts[1] == Name && options.Count < 1) throw new GraderException("statedLines check '" + check + "' needs the possible names of '" + parts[0] + "'.");
                ret.Add(new StatedField(parts[0], parts[1], parts[2], options));
            }
            if (ret.Count < 1) throw new GraderException("statedLines check '" + check + "' needs at least one field in Args[\"fields\"].");
            return ret;
        }

        /// <summary>
        /// The field as the check holds it.
        /// </summary>
        internal string Write()
        {
            return Tag + "|" + Kind + "|" + Expected + (Options.Count < 1 ? "" : "|" + String.Join(";", Options));
        }
    }
}
