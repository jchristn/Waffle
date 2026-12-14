namespace Waffle.Cli.Arguments
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One command line option: its name, value kind, bounds and help text.
    /// </summary>
    public class OptionDefinition
    {
        /// <summary>
        /// Option name including the leading dashes, for example --model.
        /// </summary>
        public string Name { get; set; } = "";

        /// <summary>
        /// Value kind.
        /// </summary>
        public OptionKindEnum Kind { get; set; } = OptionKindEnum.String;

        /// <summary>
        /// True when the option may be given more than once.
        /// </summary>
        public bool Repeatable { get; set; } = false;

        /// <summary>
        /// Lower bound for numeric options, or null.
        /// </summary>
        public double? Min { get; set; } = null;

        /// <summary>
        /// Upper bound for numeric options, or null.
        /// </summary>
        public double? Max { get; set; } = null;

        /// <summary>
        /// Allowed values for string options, or null for any value.
        /// </summary>
        public List<string>? Allowed { get; set; } = null;

        /// <summary>
        /// Placeholder shown in usage, for example &lt;name&gt;.
        /// </summary>
        public string ValueName { get; set; } = "";

        /// <summary>
        /// Default shown in usage, or empty.
        /// </summary>
        public string DefaultText { get; set; } = "";

        /// <summary>
        /// Help text.
        /// </summary>
        public string Help { get; set; } = "";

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
            if (kind == OptionKindEnum.Flag || kind == OptionKindEnum.String) throw new ArgumentException("Numeric option kinds only.", nameof(kind));
            return new OptionDefinition { Name = name, Kind = kind, ValueName = valueName, Help = help, Min = min, Max = max, DefaultText = defaultText };
        }
    }
}
