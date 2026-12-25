namespace Waffle.Cli.Arguments
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// The result of parsing a command line: positional arguments and option values, with typed getters.
    /// Values have already been validated against the option table.
    /// </summary>
    public class ParsedArguments
    {
        private readonly Dictionary<string, List<string>> _Values = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        /// <summary>
        /// Positional arguments, in order.
        /// </summary>
        public List<string> Positionals { get; } = new List<string>();

        /// <summary>
        /// The raw arguments that were parsed.
        /// </summary>
        public List<string> Raw { get; } = new List<string>();

        /// <summary>
        /// Option names that were given, in order of first appearance.
        /// </summary>
        public List<string> Given
        {
            get { return _Values.Keys.ToList(); }
        }

        /// <summary>
        /// Record a value for an option. Used by the parser.
        /// </summary>
        /// <param name="name">Option name.</param>
        /// <param name="value">Value; empty for flags.</param>
        public void Add(string name, string value)
        {
            CliGuard.NotNull(name, nameof(name));
            CliGuard.NotNull(value, nameof(value));
            List<string>? list;
            if (!_Values.TryGetValue(name, out list))
            {
                list = new List<string>();
                _Values[name] = list;
            }
            list.Add(value);
        }

        /// <summary>
        /// True when the option was given.
        /// </summary>
        /// <param name="name">Option name with dashes.</param>
        /// <returns>True when given.</returns>
        public bool Has(string name)
        {
            CliGuard.NotNull(name, nameof(name));
            return _Values.ContainsKey(name);
        }

        /// <summary>
        /// The last value of an option, or null.
        /// </summary>
        /// <param name="name">Option name.</param>
        /// <returns>Value or null.</returns>
        public string? GetString(string name)
        {
            CliGuard.NotNull(name, nameof(name));
            List<string>? list;
            if (_Values.TryGetValue(name, out list) && list.Count > 0) return list[list.Count - 1];
            return null;
        }

        /// <summary>
        /// All values of a repeatable option.
        /// </summary>
        /// <param name="name">Option name.</param>
        /// <returns>Values, empty when not given.</returns>
        public List<string> GetStrings(string name)
        {
            CliGuard.NotNull(name, nameof(name));
            List<string>? list;
            if (_Values.TryGetValue(name, out list)) return new List<string>(list);
            return new List<string>();
        }

        /// <summary>
        /// Integer value or null.
        /// </summary>
        /// <param name="name">Option name.</param>
        /// <returns>Value or null.</returns>
        public int? GetInt(string name)
        {
            CliGuard.NotNull(name, nameof(name));
            string? s = GetString(name);
            if (s == null) return null;
            return Int32.Parse(s, NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 64-bit integer value or null.
        /// </summary>
        /// <param name="name">Option name.</param>
        /// <returns>Value or null.</returns>
        public long? GetLong(string name)
        {
            CliGuard.NotNull(name, nameof(name));
            string? s = GetString(name);
            if (s == null) return null;
            return Int64.Parse(s, NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Double value or null.
        /// </summary>
        /// <param name="name">Option name.</param>
        /// <returns>Value or null.</returns>
        public double? GetDouble(string name)
        {
            CliGuard.NotNull(name, nameof(name));
            string? s = GetString(name);
            if (s == null) return null;
            return Double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Decimal value or null.
        /// </summary>
        /// <param name="name">Option name.</param>
        /// <returns>Value or null.</returns>
        public decimal? GetDecimal(string name)
        {
            CliGuard.NotNull(name, nameof(name));
            string? s = GetString(name);
            if (s == null) return null;
            return Decimal.Parse(s, NumberStyles.Number, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// True when a flag was given.
        /// </summary>
        /// <param name="name">Option name.</param>
        /// <returns>True when given.</returns>
        public bool GetFlag(string name)
        {
            CliGuard.NotNull(name, nameof(name));
            return Has(name);
        }
    }
}
