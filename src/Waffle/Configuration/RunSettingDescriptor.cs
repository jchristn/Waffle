namespace Waffle.Configuration
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// Describes one run setting. Immutable.
    /// </summary>
    public class RunSettingDescriptor
    {
        private readonly Func<RunSettings, object?> _Get;
        private readonly Action<RunSettings, object?> _Set;

        /// <summary>
        /// JSON name, for example trials.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Group for display, for example Iterations.
        /// </summary>
        public string Group { get; }

        /// <summary>
        /// Value type.
        /// </summary>
        public SettingValueTypeEnum Type { get; }

        /// <summary>
        /// Smallest value, or null.
        /// </summary>
        public double? Minimum { get; }

        /// <summary>
        /// Largest value, or null.
        /// </summary>
        public double? Maximum { get; }

        /// <summary>
        /// The built-in default as text, or null when there is none.
        /// </summary>
        public string? DefaultText { get; }

        /// <summary>
        /// Unit, or empty.
        /// </summary>
        public string Unit { get; }

        /// <summary>
        /// Whether a different value can change scores. Such overrides are part of the configuration hash.
        /// </summary>
        public bool AffectsResults { get; }

        /// <summary>
        /// What the setting does.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// Steps that use the setting.
        /// </summary>
        public IReadOnlyList<RunStepEnum> Steps { get; }

        /// <summary>
        /// Scopes that accept the setting.
        /// </summary>
        public IReadOnlyList<SettingScopeEnum> Scopes { get; }

        /// <summary>
        /// Accepted text values; empty when any text is accepted.
        /// </summary>
        public IReadOnlyList<string> AllowedValues { get; }

        internal RunSettingDescriptor(string name, string group, SettingValueTypeEnum type, double? min, double? max, string? defaultText, string unit, bool affectsResults,
            string description, IReadOnlyList<RunStepEnum> steps, IReadOnlyList<SettingScopeEnum> scopes, IReadOnlyList<string> allowed, Func<RunSettings, object?> get, Action<RunSettings, object?> set)
        {
            Name = name;
            Group = group;
            Type = type;
            Minimum = min;
            Maximum = max;
            DefaultText = defaultText;
            Unit = unit;
            AffectsResults = affectsResults;
            Description = description;
            Steps = steps;
            Scopes = scopes;
            AllowedValues = allowed;
            _Get = get;
            _Set = set;
        }

        /// <summary>
        /// Read the setting.
        /// </summary>
        /// <param name="settings">Settings. Not null.</param>
        /// <returns>Value, or null when it is not given.</returns>
        public object? Get(RunSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            return _Get(settings);
        }

        /// <summary>
        /// Write the setting.
        /// </summary>
        /// <param name="settings">Settings. Not null.</param>
        /// <param name="value">Value of the setting's type, or null.</param>
        /// <exception cref="ArgumentOutOfRangeException">The value is not valid for the setting.</exception>
        /// <exception cref="ArgumentException">The value has another type.</exception>
        public void Set(RunSettings settings, object? value)
        {
            ArgumentNullException.ThrowIfNull(settings);
            try
            {
                _Set(settings, value);
            }
            catch (InvalidCastException ex)
            {
                throw new ArgumentException(Name + " does not accept a value of type " + value!.GetType().Name + ".", nameof(value), ex);
            }
        }

        /// <summary>
        /// Check a value.
        /// </summary>
        /// <param name="value">Value, or null.</param>
        /// <returns>What is wrong with it, or null when it is valid.</returns>
        public string? Validate(object? value)
        {
            if (value == null) return null;
            switch (value)
            {
                case List<int> list:
                    if (list.Count < 1) return "must not be empty";
                    foreach (int item in list)
                    {
                        string? problem = Range(item);
                        if (problem != null) return problem;
                    }
                    return null;
                case string text:
                    if (text.Trim().Length < 1) return "must not be empty";
                    if (AllowedValues.Count > 0 && !AllowedValues.Contains(text, StringComparer.Ordinal)) return "must be one of " + String.Join(", ", AllowedValues) + " (was '" + text + "')";
                    return null;
                case bool:
                    return null;
                default:
                    double number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                    string? range = Range(number);
                    if (range != null) return range;
                    if (Name == "votes" && ((int)number) % 2 == 0) return "must be odd (was " + Format(value) + ")";
                    return null;
            }
        }

        /// <summary>
        /// A value as text that does not depend on the culture.
        /// </summary>
        /// <param name="value">Value, or null.</param>
        /// <returns>Text; empty for null.</returns>
        public static string Format(object? value)
        {
            switch (value)
            {
                case null: return "";
                case bool b: return b ? "true" : "false";
                case double d: return d.ToString("R", CultureInfo.InvariantCulture);
                case List<int> list: return String.Join(", ", list.Select(i => i.ToString(CultureInfo.InvariantCulture)));
                case IFormattable f: return f.ToString(null, CultureInfo.InvariantCulture);
                default: return value.ToString() ?? "";
            }
        }

        private string? Range(double value)
        {
            if (Double.IsNaN(value) || Double.IsInfinity(value)) return "must be a number";
            if ((Minimum == null || value >= Minimum.Value) && (Maximum == null || value <= Maximum.Value)) return null;
            return "must be between " + (Minimum ?? 0).ToString(CultureInfo.InvariantCulture) + " and " + (Maximum ?? 0).ToString(CultureInfo.InvariantCulture) + " (was " + value.ToString(CultureInfo.InvariantCulture) + ")";
        }
    }
}
