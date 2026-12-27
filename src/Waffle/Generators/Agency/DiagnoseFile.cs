namespace Waffle.Generators.Agency
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using System.Text.RegularExpressions;
    using Waffle.Generators.AgentShared;

    /// <summary>
    /// One configuration file of agency.diagnose. It takes every setting that it does not have itself from its parent.
    /// </summary>
    internal sealed class DiagnoseFile
    {
        private static readonly Regex _Number = new Regex("^[0-9]+$", RegexOptions.CultureInvariant);

        private readonly List<string> _Order = new List<string>();
        private readonly Dictionary<string, int> _Values = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<string> _Facts;

        // Last part of the path, without the extension.
        internal string Name { get; }

        // Path without the extension.
        internal string Path { get; }

        // Null for the file at the top.
        internal DiagnoseFile? Parent { get; }

        // Facts are names and texts in turn, such as the owner. They are not settings.
        internal DiagnoseFile(string path, DiagnoseFile? parent, params string[] facts)
        {
            Path = Guard.NotBlank(path, nameof(path));
            Guard.NoNulls(facts, nameof(facts));
            if (facts.Length % 2 != 0) throw new ArgumentException("Facts need names and texts in turn.", nameof(facts));
            Name = path.Substring(path.LastIndexOf('/') + 1);
            Parent = parent;
            _Facts = new List<string>(facts);
        }

        internal bool Has(string setting)
        {
            return _Values.ContainsKey(Guard.NotBlank(setting, nameof(setting)));
        }

        internal void Set(string setting, int value)
        {
            Guard.NotBlank(setting, nameof(setting));
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            if (!_Values.ContainsKey(setting)) _Order.Add(setting);
            _Values[setting] = value;
        }

        internal void Remove(string setting)
        {
            Guard.NotBlank(setting, nameof(setting));
            _Values.Remove(setting);
            _Order.Remove(setting);
        }

        // The file nearest to this one that has the setting, this one included.
        internal DiagnoseFile Source(string setting)
        {
            DiagnoseFile? at = this;
            while (at != null && !at.Has(setting)) at = at.Parent;
            return at ?? throw new ArgumentException("No file sets " + setting + ".", nameof(setting));
        }

        internal int Effective(string setting)
        {
            return Source(setting)._Values[setting];
        }

        // Formats: yaml, json and toml. The keyword names the parent.
        internal string Render(string format, string keyword)
        {
            Guard.NotBlank(format, nameof(format));
            Guard.NotBlank(keyword, nameof(keyword));
            List<string> names = new List<string>();
            List<string> values = new List<string>();
            if (Parent != null)
            {
                names.Add(keyword);
                values.Add(Parent.Path + "." + format);
            }
            for (int i = 0; i < _Facts.Count; i += 2)
            {
                names.Add(_Facts[i]);
                values.Add(_Facts[i + 1]);
            }
            foreach (string setting in _Order)
            {
                names.Add(setting);
                values.Add(AgentKit.N(_Values[setting]));
            }
            StringBuilder sb = new StringBuilder(format == "json" ? "{\n" : "");
            for (int i = 0; i < names.Count; i++)
            {
                string text = format == "yaml" || _Number.IsMatch(values[i]) ? values[i] : "\"" + values[i] + "\"";
                switch (format)
                {
                    case "yaml": sb.Append(names[i]).Append(": ").Append(text).Append('\n'); break;
                    case "toml": sb.Append(names[i]).Append(" = ").Append(text).Append('\n'); break;
                    case "json": sb.Append("  \"").Append(names[i]).Append("\": ").Append(text).Append(i < names.Count - 1 ? ",\n" : "\n"); break;
                    default: throw new ArgumentException("Unknown format '" + format + "'.", nameof(format));
                }
            }
            if (format == "json") sb.Append("}\n");
            return sb.ToString();
        }
    }
}
