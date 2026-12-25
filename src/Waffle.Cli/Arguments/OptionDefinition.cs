namespace Waffle.Cli.Arguments
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One command line option: its name, value kind, bounds and help text.
    /// </summary>
    public class OptionDefinition
    {
        private string _Name = "";
        private double? _Min = null;
        private double? _Max = null;
        private string _ValueName = "";
        private string _DefaultText = "";
        private string _Help = "";
        private OptionKindEnum _Kind = OptionKindEnum.String;

        /// <summary>
        /// Option name including the leading dashes, for example --model.
        /// Not null.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Value kind.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public OptionKindEnum Kind
        {
            get { return _Kind; }
            set { _Kind = CliGuard.Defined(value); }
        }

        /// <summary>
        /// True when the option may be given more than once.
        /// </summary>
        public bool Repeatable { get; set; } = false;

        /// <summary>
        /// Lower bound for numeric options, or null.
        /// Any finite number. Default null.
        /// </summary>
        public double? Min
        {
            get { return _Min; }
            set { _Min = CliGuard.Finite(value); }
        }

        /// <summary>
        /// Upper bound for numeric options, or null.
        /// Any finite number. Default null.
        /// </summary>
        public double? Max
        {
            get { return _Max; }
            set { _Max = CliGuard.Finite(value); }
        }

        /// <summary>
        /// Allowed values for string options, or null for any value.
        /// </summary>
        public List<string>? Allowed { get; set; } = null;

        /// <summary>
        /// Placeholder shown in usage, for example &lt;name&gt;.
        /// Not null.
        /// </summary>
        public string ValueName
        {
            get { return _ValueName; }
            set { _ValueName = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Default shown in usage, or empty.
        /// Not null.
        /// </summary>
        public string DefaultText
        {
            get { return _DefaultText; }
            set { _DefaultText = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Help text.
        /// Not null.
        /// </summary>
        public string Help
        {
            get { return _Help; }
            set { _Help = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// True when the option's value is a secret that must be redacted from recorded command lines.
        /// </summary>
        public bool Secret { get; set; } = false;

        /// <summary>
        /// Create a flag option.
        /// </summary>
        /// <param name="name">Name with dashes.</param>
        /// <param name="help">Help text.</param>
        /// <returns>Definition.</returns>
        public static OptionDefinition Flag(string name, string help)
        {
            CliGuard.NotNull(name, nameof(name));
            CliGuard.NotNull(help, nameof(help));
            return new OptionDefinition { Name = name, Kind = OptionKindEnum.Flag, Help = help };
        }

        /// <summary>
        /// Create a string option.
        /// </summary>
        /// <param name="name">Name with dashes.</param>
        /// <param name="valueName">Placeholder.</param>
        /// <param name="help">Help text.</param>
        /// <param name="defaultText">Default shown in usage.</param>
        /// <param name="allowed">Allowed values or null.</param>
        /// <param name="repeatable">True when repeatable.</param>
        /// <returns>Definition.</returns>
        public static OptionDefinition Str(string name, string valueName, string help, string defaultText = "", List<string>? allowed = null, bool repeatable = false)
        {
            CliGuard.NotNull(name, nameof(name));
            CliGuard.NotNull(valueName, nameof(valueName));
            CliGuard.NotNull(help, nameof(help));
            CliGuard.NotNull(defaultText, nameof(defaultText));
            return new OptionDefinition { Name = name, Kind = OptionKindEnum.String, ValueName = valueName, Help = help, DefaultText = defaultText, Allowed = allowed, Repeatable = repeatable };
        }

        /// <summary>
        /// Create a numeric option.
        /// </summary>
        /// <param name="name">Name with dashes.</param>
        /// <param name="kind">Numeric kind.</param>
        /// <param name="valueName">Placeholder.</param>
        /// <param name="help">Help text.</param>
        /// <param name="min">Lower bound or null.</param>
        /// <param name="max">Upper bound or null.</param>
        /// <param name="defaultText">Default shown in usage.</param>
        /// <returns>Definition.</returns>
        public static OptionDefinition Num(string name, OptionKindEnum kind, string valueName, string help, double? min, double? max, string defaultText = "")
        {
            CliGuard.Defined(kind, nameof(kind));
            CliGuard.NotNull(name, nameof(name));
            CliGuard.NotNull(valueName, nameof(valueName));
            CliGuard.NotNull(help, nameof(help));
            CliGuard.NotNull(defaultText, nameof(defaultText));
            if (kind == OptionKindEnum.Flag || kind == OptionKindEnum.String) throw new ArgumentException("Numeric option kinds only.", nameof(kind));
            if (min > max) throw new ArgumentOutOfRangeException(nameof(min), min, "The lower bound is above the upper bound.");
            return new OptionDefinition { Name = name, Kind = kind, ValueName = valueName, Help = help, Min = min, Max = max, DefaultText = defaultText };
        }
    }
}
