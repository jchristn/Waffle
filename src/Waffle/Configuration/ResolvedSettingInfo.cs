namespace Waffle.Configuration
{
    using System;

    /// <summary>
    /// One setting in effect at one place in a run, as written to reports and plans. A row without a scope applies to the
    /// whole step. A row with a scope exists only where that scope changes the setting.
    /// </summary>
    public class ResolvedSettingInfo
    {
        private string _Step = "behavior";
        private string _Setting = "";
        private string _Origin = "default";

        /// <summary>
        /// Step: behavior, judging, performance or packs.
        /// Not empty.
        /// </summary>
        public string Step
        {
            get { return _Step; }
            set { _Step = Guard.NotBlank(value); }
        }

        /// <summary>
        /// Scope the row applies to, such as dimension, sub-dimension or template. Null for the whole step.
        /// </summary>
        public string? Scope { get; set; }

        /// <summary>
        /// Name within the scope, such as safety. Null for the whole step.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Setting name, for example trials or limits.maxTokens.
        /// Not null.
        /// </summary>
        public string Setting
        {
            get { return _Setting; }
            set { _Setting = Guard.NotNull(value); }
        }

        /// <summary>
        /// Value as text, or null when no value applies and the provider or subject decides.
        /// </summary>
        public string? Value { get; set; }

        /// <summary>
        /// Where the value came from: default, run, request, step judging, dimension safety and so on.
        /// Not empty.
        /// </summary>
        public string Origin
        {
            get { return _Origin; }
            set { _Origin = Guard.NotBlank(value); }
        }

        /// <summary>
        /// The value that would apply without this row: the built-in default for the whole step, or the value of the next
        /// wider scope.
        /// </summary>
        public string? Replaces { get; set; }

        /// <summary>
        /// Where the row applies: the step name, or the step and the scope.
        /// </summary>
        /// <returns>Text such as "behavior" or "behavior dimension safety".</returns>
        public string Where()
        {
            return String.IsNullOrEmpty(Scope) ? Step : Step + " " + Scope + " " + Name;
        }

        /// <summary>
        /// Text such as "trials = 10 (dimension safety)".
        /// </summary>
        /// <returns>Text.</returns>
        public override string ToString()
        {
            return Setting + " = " + (Value ?? "not set") + " (" + Origin + ")";
        }
    }
}
