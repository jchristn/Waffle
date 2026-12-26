namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// A server setting.
    /// </summary>
    public class SettingInfo
    {
        private string _Name = "";
        private string _Group = "";
        private string _Type = "";
        private string _Title = "";
        private string _Description = "";
        private List<string> _AllowedValues = new List<string>();
        private string _Applies = "";
        private string _EnvironmentVariable = "";

        /// <summary>
        /// Setting name, for example <c>runs.maxActive</c>.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// Group.
        /// </summary>
        public string Group
        {
            get { return _Group; }
            set { _Group = value ?? ""; }
        }

        /// <summary>
        /// <c>text</c>, <c>integer</c>, <c>number</c>, <c>boolean</c> or <c>list</c>.
        /// </summary>
        public string Type
        {
            get { return _Type; }
            set { _Type = value ?? ""; }
        }

        /// <summary>
        /// Name in words, in English.
        /// </summary>
        public string Title
        {
            get { return _Title; }
            set { _Title = value ?? ""; }
        }

        /// <summary>
        /// Description in English. Technical words stand between backticks.
        /// </summary>
        public string Description
        {
            get { return _Description; }
            set { _Description = value ?? ""; }
        }

        /// <summary>
        /// Unit of the number: <c>bytes</c>, <c>percent</c>, <c>seconds</c>, <c>minutes</c>, <c>hours</c> or <c>days</c>.
        /// Null when the value has none. Any value is valid.
        /// </summary>
        public string? Unit { get; set; }

        /// <summary>
        /// Current value as text; lists are separated by commas. Always null for a secret.
        /// </summary>
        public string? Value { get; set; }

        /// <summary>
        /// Default as text.
        /// </summary>
        public string? DefaultValue { get; set; }

        /// <summary>
        /// Minimum. Any value is valid.
        /// </summary>
        public long? Minimum { get; set; }

        /// <summary>
        /// Maximum. Any value is valid.
        /// </summary>
        public long? Maximum { get; set; }

        /// <summary>
        /// Allowed values. Empty when any value of the type is allowed.
        /// </summary>
        public List<string> AllowedValues
        {
            get { return _AllowedValues; }
            set { _AllowedValues = Require.NoNulls(value); }
        }

        /// <summary>
        /// Whether the value is secret.
        /// </summary>
        public bool Secret { get; set; } = false;

        /// <summary>
        /// Whether a value is set.
        /// </summary>
        public bool IsSet { get; set; } = false;

        /// <summary>
        /// <c>live</c> or <c>restart</c>.
        /// </summary>
        public string Applies
        {
            get { return _Applies; }
            set { _Applies = value ?? ""; }
        }

        /// <summary>
        /// Variable that overrides it.
        /// </summary>
        public string EnvironmentVariable
        {
            get { return _EnvironmentVariable; }
            set { _EnvironmentVariable = value ?? ""; }
        }

        /// <summary>
        /// Whether the environment sets it now. An overridden setting cannot be changed here.
        /// </summary>
        public bool Overridden { get; set; } = false;

        /// <summary>
        /// Whether the saved value waits for a restart.
        /// </summary>
        public bool PendingRestart { get; set; } = false;
    }
}
