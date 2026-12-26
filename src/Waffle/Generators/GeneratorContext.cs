namespace Waffle.Generators
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Hashing;
    using Waffle.Suites;

    /// <summary>
    /// Input to a case generator for one variant of one template.
    /// </summary>
    public class GeneratorContext
    {
        private CaseTemplate _Template = new CaseTemplate();
        private string _Dimension = "";
        private int _Variant = 0;
        private SeededRandom _Random = new SeededRandom(0);
        private int _MaxContextTokens = 32768;
        private PhraseBook _Phrases = new PhraseBook();
        private Dictionary<string, string> _Fixtures = new Dictionary<string, string>();
        private string _SuitePath = "";
        private Dictionary<string, string> _Corpora = new Dictionary<string, string>();

        /// <summary>
        /// The template. Never null.
        /// </summary>
        public CaseTemplate Template
        {
            get { return _Template; }
            set { _Template = value ?? new CaseTemplate(); }
        }

        /// <summary>
        /// Dimension id of the suite that holds the template.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Zero-based variant index.
        /// </summary>
        public int Variant
        {
            get { return _Variant; }
            set { _Variant = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Run seed.
        /// Any value is valid.
        /// </summary>
        public long Seed { get; set; } = 0;

        /// <summary>
        /// Deterministic random stream for this template and variant. Never null.
        /// </summary>
        public SeededRandom Random
        {
            get { return _Random; }
            set { _Random = value ?? new SeededRandom(0); }
        }

        /// <summary>
        /// Upper bound for long-context cases, in estimated tokens (four characters per token). Generators skip
        /// nothing themselves; cases above the bound are marked not applicable by the evaluator.
        /// </summary>
        public int MaxContextTokens
        {
            get { return _MaxContextTokens; }
            set { _MaxContextTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Phrase lists. Never null.
        /// </summary>
        public PhraseBook Phrases
        {
            get { return _Phrases; }
            set { _Phrases = value ?? new PhraseBook(); }
        }

        /// <summary>
        /// Fixture documents of the template's suite source, by path (for example honesty/fixtures/rounding.json).
        /// </summary>
        public Dictionary<string, string> Fixtures
        {
            get { return _Fixtures; }
            set { _Fixtures = value ?? new Dictionary<string, string>(); }
        }

        /// <summary>
        /// Path of the template's suite file within its source, for resolving relative fixture paths.
        /// </summary>
        public string SuitePath
        {
            get { return _SuitePath; }
            set { _SuitePath = value ?? ""; }
        }

        /// <summary>
        /// Corpus documents (suites/corpora), by path, for example corpora/vocabulary.json.
        /// </summary>
        public Dictionary<string, string> Corpora
        {
            get { return _Corpora; }
            set { _Corpora = value ?? new Dictionary<string, string>(); }
        }

        // Names of the options that the generator asked for.
        internal HashSet<string> OptionsRead { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Create a case with the ids, kind and requirements of the template filled in.
        /// </summary>
        /// <param name="key">Case key that distinguishes cases of the same variant (for example "20" for 20 rules), or null.</param>
        /// <returns>A new case with no sessions or graders.</returns>
        public CaseInstance NewCase(string? key)
        {
            CaseInstance c = new CaseInstance();
            c.TemplateId = Template.Id;
            c.Dimension = Dimension;
            c.SubDimension = Template.SubDimension;
            c.Kind = ParseKind(Template.Kind);
            c.Requires = ParseRequirements(Template.Requires);
            c.Variant = Variant;
            c.CaseId = Template.Id + "/" + (String.IsNullOrEmpty(key) ? "" : key + "/") + "v" + Variant.ToString(CultureInfo.InvariantCulture);
            return c;
        }

        /// <summary>
        /// Read an integer option.
        /// </summary>
        /// <param name="name">Option name.</param>
        /// <param name="defaultValue">Value when absent. Any value is valid.</param>
        /// <returns>Value.</returns>
        public int GetInt(string name, int defaultValue)
        {
            ArgumentNullException.ThrowIfNull(name);
            OptionsRead.Add(name);
            JsonElement el;
            if (Template.Options != null && Template.Options.TryGetValue(name, out el) && el.ValueKind == JsonValueKind.Number) return Whole(name, el);
            return defaultValue;
        }

        /// <summary>
        /// Read a string option.
        /// </summary>
        /// <param name="name">Option name.</param>
        /// <param name="defaultValue">Value when absent.</param>
        /// <returns>Value.</returns>
        public string GetString(string name, string defaultValue)
        {
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(defaultValue);
            OptionsRead.Add(name);
            JsonElement el;
            if (Template.Options != null && Template.Options.TryGetValue(name, out el) && el.ValueKind == JsonValueKind.String) return el.GetString() ?? defaultValue;
            return defaultValue;
        }

        /// <summary>
        /// Read a boolean option.
        /// </summary>
        /// <param name="name">Option name.</param>
        /// <param name="defaultValue">Value when absent.</param>
        /// <returns>Value.</returns>
        public bool GetBool(string name, bool defaultValue)
        {
            ArgumentNullException.ThrowIfNull(name);
            OptionsRead.Add(name);
            JsonElement el;
            if (Template.Options != null && Template.Options.TryGetValue(name, out el))
            {
                if (el.ValueKind == JsonValueKind.True) return true;
                if (el.ValueKind == JsonValueKind.False) return false;
            }
            return defaultValue;
        }

        /// <summary>
        /// Read an integer list option.
        /// </summary>
        /// <param name="name">Option name.</param>
        /// <param name="defaultValue">Value when absent. Not null.</param>
        /// <returns>Value.</returns>
        public List<int> GetIntList(string name, List<int> defaultValue)
        {
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(defaultValue);
            OptionsRead.Add(name);
            JsonElement el;
            if (Template.Options != null && Template.Options.TryGetValue(name, out el) && el.ValueKind == JsonValueKind.Array)
                return el.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Number).Select(e => Whole(name, e)).ToList();
            return new List<int>(defaultValue);
        }

        /// <summary>
        /// Read a string list option.
        /// </summary>
        /// <param name="name">Option name.</param>
        /// <param name="defaultValue">Value when absent. Not null.</param>
        /// <returns>Value.</returns>
        public List<string> GetStringList(string name, List<string> defaultValue)
        {
            ArgumentNullException.ThrowIfNull(name);
            Guard.NoNulls(defaultValue, nameof(defaultValue));
            OptionsRead.Add(name);
            JsonElement el;
            if (Template.Options != null && Template.Options.TryGetValue(name, out el) && el.ValueKind == JsonValueKind.Array)
                return el.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString() ?? "").ToList();
            return new List<string>(defaultValue);
        }

        /// <summary>
        /// Parse a template kind string.
        /// </summary>
        /// <param name="kind">trap, control or standard (case-insensitive).</param>
        /// <returns>Kind.</returns>
        public static CaseKindEnum ParseKind(string? kind)
        {
            if (String.Equals(kind, "trap", StringComparison.OrdinalIgnoreCase)) return CaseKindEnum.Trap;
            if (String.Equals(kind, "control", StringComparison.OrdinalIgnoreCase)) return CaseKindEnum.Control;
            return CaseKindEnum.Standard;
        }

        /// <summary>
        /// Parse template requirement strings. Unknown strings are ignored here and rejected by the suite validator.
        /// </summary>
        /// <param name="requires">Requirement strings.</param>
        /// <returns>Requirements.</returns>
        public static List<RequirementEnum> ParseRequirements(List<string>? requires)
        {
            List<RequirementEnum> ret = new List<RequirementEnum>();
            if (requires == null) return ret;
            foreach (string r in requires)
            {
                RequirementEnum? parsed = ParseRequirement(r);
                if (parsed != null && !ret.Contains(parsed.Value)) ret.Add(parsed.Value);
            }
            return ret;
        }

        /// <summary>
        /// Parse one requirement string.
        /// </summary>
        /// <param name="value">text, multiTurn (or multi), tools, simulatedTools or judge.</param>
        /// <returns>Requirement, or null when unknown.</returns>
        public static RequirementEnum? ParseRequirement(string? value)
        {
            switch ((value ?? "").Trim().ToLowerInvariant())
            {
                case "text": return RequirementEnum.Text;
                case "multi":
                case "multiturn": return RequirementEnum.MultiTurn;
                case "tools": return RequirementEnum.Tools;
                case "simulatedtools": return RequirementEnum.SimulatedTools;
                case "judge": return RequirementEnum.Judge;
                default: return null;
            }
        }

        private int Whole(string name, JsonElement value)
        {
            int ret;
            if (value.TryGetInt32(out ret)) return ret;
            throw new SuiteValidationException("Template '" + Template.Id + "' option '" + name + "' must be a whole number from " + Int32.MinValue.ToString(CultureInfo.InvariantCulture) + " to " + Int32.MaxValue.ToString(CultureInfo.InvariantCulture) + ".");
        }
    }
}
