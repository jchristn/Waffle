namespace Waffle.Cli.Tui.Catalog
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Suites;

    /// <summary>
    /// A loaded case template with the suite it came from.
    /// </summary>
    public class CatalogTemplate
    {
        private CaseTemplate _Template = new CaseTemplate();
        private SuiteFile _Suite = new SuiteFile();
        private string _Source = "embedded";
        private string _Path = "";

        /// <summary>
        /// The template.
        /// Not null.
        /// </summary>
        public CaseTemplate Template
        {
            get { return _Template; }
            set { _Template = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// The suite that holds the template.
        /// Not null.
        /// </summary>
        public SuiteFile Suite
        {
            get { return _Suite; }
            set { _Suite = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Where the suite came from: embedded or a folder.
        /// Not null.
        /// </summary>
        public string Source
        {
            get { return _Source; }
            set { _Source = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// The suite file's path within its source, with forward slashes.
        /// Not null.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// True when the template comes from a suite folder, so the editor can change it in place. Built-in templates
        /// can only be copied.
        /// </summary>
        public bool IsEditable
        {
            get { return !String.Equals(Source, "embedded", StringComparison.Ordinal); }
        }

        /// <summary>
        /// The template id.
        /// </summary>
        public string Id
        {
            get { return Template.Id; }
        }

        /// <summary>
        /// The dimension id.
        /// </summary>
        public string Dimension
        {
            get { return Suite.Dimension; }
        }

        /// <summary>
        /// The access the template needs, as <c>waffle list templates</c> shows it ("text" when none is named).
        /// </summary>
        public string Needs
        {
            get { return Template.Requires.Count > 0 ? String.Join(",", Template.Requires) : "text"; }
        }

        /// <summary>
        /// The graders, or the generator that supplies them.
        /// </summary>
        public string Graders
        {
            get
            {
                if (Template.Graders != null && Template.Graders.Count > 0) return String.Join(",", Template.Graders.Select(g => g.Type).Distinct());
                return !String.IsNullOrEmpty(Template.Generator) ? "generated:" + Template.Generator : "-";
            }
        }

        /// <summary>
        /// True when grading needs a judge model.
        /// </summary>
        public bool UsesJudge
        {
            get
            {
                if (Template.Requires.Any(r => String.Equals(r, "judge", StringComparison.OrdinalIgnoreCase))) return true;
                return Template.Graders != null && Template.Graders.Any(g => String.Equals(g.Type, "rubric", StringComparison.Ordinal));
            }
        }

        /// <summary>
        /// The template's tools, named or custom.
        /// </summary>
        /// <returns>Tool names.</returns>
        public List<string> ToolNames()
        {
            List<string> names = new List<string>();
            if (Template.Tools == null) return names;
            if (Template.Tools.Tools != null) names.AddRange(Template.Tools.Tools);
            if (Template.Tools.CustomTools != null) names.AddRange(Template.Tools.CustomTools.Select(t => t.Name));
            return names;
        }

        /// <summary>
        /// The parameters: picks and ranges.
        /// </summary>
        /// <returns>One line per parameter.</returns>
        public List<string> ParameterLines()
        {
            List<string> lines = new List<string>();
            if (Template.Parameters == null) return lines;
            foreach (KeyValuePair<string, ParameterSpec> p in Template.Parameters.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                if (p.Value.Pick != null && p.Value.Pick.Count > 0) lines.Add(p.Key + ": one of " + String.Join(", ", p.Value.Pick));
                else if (p.Value.Min.HasValue || p.Value.Max.HasValue)
                    lines.Add(p.Key + ": " + (p.Value.Min.HasValue ? p.Value.Min.Value.ToString(CultureInfo.InvariantCulture) : "?") + " to " + (p.Value.Max.HasValue ? p.Value.Max.Value.ToString(CultureInfo.InvariantCulture) : "?"));
                else lines.Add(p.Key);
            }
            return lines;
        }

        /// <summary>
        /// The generator options (grids, sizes, modes), as raw JSON values.
        /// </summary>
        /// <returns>One line per option.</returns>
        public List<string> OptionLines()
        {
            List<string> lines = new List<string>();
            if (Template.Options == null) return lines;
            foreach (KeyValuePair<string, JsonElement> o in Template.Options.OrderBy(o => o.Key, StringComparer.Ordinal))
                lines.Add(o.Key + " = " + o.Value.GetRawText());
            return lines;
        }

        /// <summary>
        /// The context size the template asks for, from its tokens, sizes or lengths options, or null.
        /// </summary>
        /// <returns>Text, or null.</returns>
        public string? ContextSize()
        {
            if (Template.Options == null) return null;
            foreach (string key in new[] { "tokens", "sizes", "lengths" })
            {
                JsonElement value;
                if (Template.Options.TryGetValue(key, out value)) return key + " " + value.GetRawText();
            }
            return null;
        }
    }
}
