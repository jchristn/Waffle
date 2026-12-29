namespace Waffle.Catalog
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Exceptions;

    /// <summary>
    /// Parses a dimension selection such as "full,-writing" or "quick,honesty.reporting,-output.csv.quoting".
    /// Items are presets, dimensions, sub-dimensions or template ids; a leading "-" excludes. Items are applied in
    /// order. Thread safe (stateless).
    /// </summary>
    public static class SelectionParser
    {
        /// <summary>
        /// Parse a selection.
        /// </summary>
        /// <param name="items">Selection items (each may itself contain commas).</param>
        /// <param name="templates">Every known template: template id to (dimension id, sub-dimension id), as two dictionaries.</param>
        /// <param name="templateDimension">Template id to dimension id.</param>
        /// <param name="templateSubDimension">Template id to sub-dimension id.</param>
        /// <returns>Selection.</returns>
        /// <exception cref="WaffleConfigurationException">An item is unknown or the selection is empty; the message lists valid names.</exception>
        public static Selection Parse(IEnumerable<string?> items, IEnumerable<string> templates, IDictionary<string, string> templateDimension, IDictionary<string, string> templateSubDimension)
        {
            return Parse(items, templates, templateDimension, templateSubDimension, name => false);
        }

        // A name of tests that are off is known, so leaving it out does nothing and asking for it says why it cannot run.
        internal static Selection Parse(IEnumerable<string?> items, IEnumerable<string> templates, IDictionary<string, string> templateDimension, IDictionary<string, string> templateSubDimension, Func<string, bool> isOff)
        {
            ArgumentNullException.ThrowIfNull(isOff);
            ArgumentNullException.ThrowIfNull(items);
            templates = Guard.NoNulls(templates, nameof(templates));
            Guard.NoNullValues(templateDimension, nameof(templateDimension));
            Guard.NoNullValues(templateSubDimension, nameof(templateSubDimension));

            List<string> allTemplates = templates.ToList();
            List<string> tokens = new List<string>();
            foreach (string? item in items)
            {
                if (item == null) continue;
                foreach (string part in item.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string t = part.Trim();
                    if (t.Length > 0) tokens.Add(t);
                }
            }
            if (tokens.Count < 1) throw new WaffleConfigurationException("The dimension selection is empty. Valid presets: " + String.Join(", ", DimensionCatalog.PresetNames) + ".");

            HashSet<string> selected = new HashSet<string>(StringComparer.Ordinal);
            List<string> namedSubs = new List<string>();
            List<string> unknown = new List<string>();
            List<string> off = new List<string>();
            foreach (string token in tokens)
            {
                bool exclude = token.StartsWith("-", StringComparison.Ordinal);
                string name = exclude ? token.Substring(1) : token;
                List<string> matched = Resolve(name, allTemplates, templateDimension, templateSubDimension);
                if (matched.Count < 1 && DimensionCatalog.GetPreset(name) == null && DimensionCatalog.Get(name) == null)
                {
                    if (!isOff(name)) unknown.Add(name);
                    else if (!exclude) off.Add(name);
                    continue;
                }
                if (!exclude && templateSubDimension.Values.Contains(name)) namedSubs.Add(name);
                foreach (string m in matched)
                {
                    if (exclude) selected.Remove(m);
                    else selected.Add(m);
                }
            }

            if (unknown.Count > 0)
            {
                throw new WaffleConfigurationException("Unknown dimension selection item(s): " + String.Join(", ", unknown) + ". Valid presets: "
                    + String.Join(", ", DimensionCatalog.PresetNames) + ". Valid dimensions: " + String.Join(", ", DimensionCatalog.Dimensions.Select(d => d.Id))
                    + ". Sub-dimensions and template ids are listed by 'waffle list dimensions' and 'waffle list cases'.");
            }

            if (off.Count > 0) throw new WaffleConfigurationException("The selection names tests that are turned off (enabled is false): " + String.Join(", ", off) + ".");

            Selection sel = new Selection();
            sel.Requested = String.Join(",", tokens);
            sel.Templates = allTemplates.Where(t => selected.Contains(t)).ToList();
            sel.Dimensions = sel.Templates.Select(t => templateDimension[t]).Distinct().OrderBy(d => DimensionCatalog.IndexOf(d)).ThenBy(d => d, StringComparer.Ordinal).ToList();
            sel.SubDimensions = namedSubs.Distinct().ToList();
            if (sel.Templates.Count < 1) throw new WaffleConfigurationException("The selection '" + sel.Requested + "' selects no case templates.");
            return sel;
        }

        private static List<string> Resolve(string name, List<string> templates, IDictionary<string, string> templateDimension, IDictionary<string, string> templateSubDimension)
        {
            List<string>? preset = DimensionCatalog.GetPreset(name);
            if (preset != null) return templates.Where(t => preset.Contains(templateDimension[t])).ToList();
            List<string> byDimension = templates.Where(t => String.Equals(templateDimension[t], name, StringComparison.Ordinal)).ToList();
            if (byDimension.Count > 0) return byDimension;
            List<string> bySub = templates.Where(t => String.Equals(templateSubDimension[t], name, StringComparison.Ordinal)).ToList();
            if (bySub.Count > 0) return bySub;
            return templates.Where(t => String.Equals(t, name, StringComparison.Ordinal)).ToList();
        }
    }
}
