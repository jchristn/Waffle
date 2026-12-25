namespace Test.Shared.Server.Docs
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Test.Shared.Core;

    /// <summary>
    /// The contract document, which holds the words for every field with its limits and default. A test of its own compares it
    /// with the code.
    /// </summary>
    internal sealed class ContractFile
    {
        private readonly Dictionary<string, string> _Routes = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _Filters = new Dictionary<string, string>();
        private readonly Dictionary<string, List<string[]>> _Fields = new Dictionary<string, List<string[]>>();

        /// <summary>The part about formats, sign-in, roles, lists and errors.</summary>
        public string Conventions { get; }

        /// <summary>The part about the event socket.</summary>
        public string Events { get; }

        /// <summary>
        /// Read it.
        /// </summary>
        public ContractFile()
        {
            string text = File.ReadAllText(Path.Combine((RepoPaths.FindRoot() ?? throw new InvalidOperationException("The repository was not found.")), "docs", "contracts", "rest-contracts.md")).Replace("\r\n", "\n", StringComparison.Ordinal);
            string[] parts = Regex.Split(text, "\n(?=## )");
            Conventions = parts.First(p => p.StartsWith("## Conventions", StringComparison.Ordinal)).Trim();
            Events = parts.First(p => p.StartsWith("## Events", StringComparison.Ordinal)).Trim();
            foreach (Match row in Regex.Matches(text, @"^\| (GET|POST|PUT|PATCH|DELETE) \| `([^`]+)` \|.*\| ([^|]*) \|$", RegexOptions.Multiline)) _Routes[row.Groups[1].Value + " " + row.Groups[2].Value] = row.Groups[3].Value.Trim();
            foreach (Match row in Regex.Matches(text, @"^`(\w+)`: (.*)$", RegexOptions.Multiline)) _Filters[row.Groups[1].Value] = row.Groups[2].Value;
            foreach (string section in Regex.Split(text, "\n(?=### )").Where(s => s.StartsWith("### ", StringComparison.Ordinal)))
            {
                string name = section.Substring(4, section.IndexOf('\n', StringComparison.Ordinal) - 4).Trim();
                List<string[]> rows = Regex.Matches(section, @"^\| `(\w+)` \| (.+?) \| (no|yes) \| (.*) \|$", RegexOptions.Multiline).Select(r => new string[] { r.Groups[1].Value, r.Groups[2].Value, r.Groups[4].Value }).ToList();
                if (rows.Count > 0) _Fields[name] = rows;
            }
        }

        /// <summary>
        /// Description of a route.
        /// </summary>
        /// <param name="key">Method and path.</param>
        /// <returns>Text, or null when it is not in the file.</returns>
        public string? Route(string key)
        {
            ArgumentNullException.ThrowIfNull(key);
            return _Routes.GetValueOrDefault(key);
        }

        /// <summary>
        /// Orders and searched fields of a filter.
        /// </summary>
        /// <param name="type">Name of the filter type.</param>
        /// <returns>Text, or null when there is none.</returns>
        public string? Filter(string type)
        {
            ArgumentNullException.ThrowIfNull(type);
            string? line = _Filters.GetValueOrDefault(type);
            int at = line == null ? -1 : line.IndexOf("Sorts by", StringComparison.Ordinal);
            return at < 0 ? null : line!.Substring(at);
        }

        /// <summary>
        /// Fields of a type: name, type and description.
        /// </summary>
        /// <param name="type">Type name.</param>
        /// <returns>Rows. Empty for an unknown type.</returns>
        public IReadOnlyList<string[]> Fields(string type)
        {
            ArgumentNullException.ThrowIfNull(type);
            return _Fields.GetValueOrDefault(type) ?? new List<string[]>();
        }
    }
}
