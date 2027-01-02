namespace Waffle.Generators.Prose
{
    using System.Collections.Generic;

    /// <summary>
    /// A change that is still to be made, in one or more files.
    /// </summary>
    internal sealed class ConfigChange
    {
        private readonly List<string> _Services;

        internal ConfigChange(List<string> services, string setting, string value, string? first)
        {
            _Services = Guard.NoNulls(services, nameof(services));
            Setting = Guard.NotBlank(setting, nameof(setting));
            Value = Guard.NotBlank(value, nameof(value));
            First = first;
        }

        internal List<string> Services
        {
            get { return _Services; }
        }

        internal string Setting { get; }

        // The value that the service needs in the end.
        internal string Value { get; }

        // The value that was decided on first and corrected later, or null.
        internal string? First { get; }
    }
}
