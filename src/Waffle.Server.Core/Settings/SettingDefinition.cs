namespace Waffle.Server.Core.Settings
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// Describes one setting, and reads and writes it as text.
    /// </summary>
    public sealed class SettingDefinition
    {
        private readonly Func<ServerSettings, string?> _Get;
        private readonly Action<ServerSettings, string> _Set;

        /// <summary>
        /// Name, such as <c>runs.maxActive</c>.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Group, the part of the name before the dot.
        /// </summary>
        public string Group { get; }

        /// <summary>
        /// <c>text</c>, <c>integer</c>, <c>boolean</c> or <c>list</c>.
        /// </summary>
        public string Type { get; }

        /// <summary>
        /// Name in words, in English. The dashboard translates it.
        /// </summary>
        public string Title { get; }

        /// <summary>
        /// Description in English, with technical words between backticks. The dashboard translates it.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// What a number counts: one of <see cref="SettingUnits.All"/>. Null when the title says it, or for other types.
        /// </summary>
        public string? Unit { get; private init; }

        /// <summary>
        /// Smallest value of a number.
        /// </summary>
        public long? Minimum { get; private init; }

        /// <summary>
        /// Largest value of a number.
        /// </summary>
        public long? Maximum { get; private init; }

        /// <summary>
        /// Allowed values. Empty when any value is allowed.
        /// </summary>
        public IReadOnlyList<string> AllowedValues { get; private init; } = new List<string>();

        /// <summary>
        /// Whether the value must never be shown.
        /// </summary>
        public bool Secret { get; private init; }

        /// <summary>
        /// Whether a change applies at once. Otherwise it waits for a restart.
        /// </summary>
        public bool Live { get; }

        /// <summary>
        /// Variable that overrides the settings file.
        /// </summary>
        public string EnvironmentVariable
        {
            get { return "WAFFLE_" + Regex.Replace(Name, "(?<=[a-z])([A-Z])", "_$1", RegexOptions.CultureInvariant).Replace('.', '_').ToUpperInvariant(); }
        }

        private SettingDefinition(string name, string type, string title, string description, bool live, Func<ServerSettings, string?> get, Action<ServerSettings, string> set)
        {
            Name = Require.NotBlank(name, nameof(name));
            Group = name.Split('.')[0];
            Type = type;
            Title = Require.NotBlank(title, nameof(title));
            Description = Require.NotBlank(description, nameof(description));
            Live = live;
            _Get = get;
            _Set = set;
        }

        /// <summary>
        /// Read the value as text.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <returns>Value, or null when it is not set.</returns>
        public string? Get(ServerSettings settings)
        {
            return _Get(Require.NotNull(settings, nameof(settings)));
        }

        /// <summary>
        /// Set the value from text.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <param name="value">Value.</param>
        /// <exception cref="FieldException">The value is not allowed.</exception>
        public void Set(ServerSettings settings, string value)
        {
            Require.NotNull(settings, nameof(settings));
            Require.NotNull(value, nameof(value));
            _Set(settings, value);
        }

        internal static SettingDefinition Number(string name, string title, string description, string? unit, long min, long max, bool live, Func<ServerSettings, long> get, Action<ServerSettings, long> set)
        {
            return new SettingDefinition(name, "integer", title, description, live, s => get(s).ToString(CultureInfo.InvariantCulture), (s, v) =>
            {
                if (!Int64.TryParse(v.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long number)) throw new FieldException(name, "invalid", name + " must be a whole number.");
                set(s, Require.Range(number, min, max, name));
            })
            { Minimum = min, Maximum = max, Unit = unit == null || SettingUnits.All.Contains(unit) ? unit : throw new ArgumentException("There is no unit " + unit + ".", nameof(unit)) };
        }

        internal static SettingDefinition Flag(string name, string title, string description, bool live, Func<ServerSettings, bool> get, Action<ServerSettings, bool> set)
        {
            return new SettingDefinition(name, "boolean", title, description, live, s => get(s) ? "true" : "false", (s, v) =>
            {
                if (!Boolean.TryParse(v, out bool flag)) throw new FieldException(name, "invalid", name + " must be true or false.");
                set(s, flag);
            });
        }

        internal static SettingDefinition List(string name, string title, string description, bool live, Func<ServerSettings, List<string>> get, Action<ServerSettings, List<string>> set)
        {
            return new SettingDefinition(name, "list", title, description, live, s => String.Join(",", get(s)), (s, v) =>
            {
                Require.MaxLength(v, 16384, name);
                set(s, v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.Ordinal).ToList());
            });
        }

        internal static SettingDefinition Text(string name, string title, string description, bool live, bool secret, List<string> allowed, Func<ServerSettings, string?> get, Action<ServerSettings, string?> set)
        {
            return new SettingDefinition(name, "text", title, description, live, get, set) { Secret = secret, AllowedValues = allowed };
        }
    }
}
