namespace Waffle.Comparison
{
    using Waffle.Configuration;

    /// <summary>
    /// A setting whose value differs between two reports.
    /// </summary>
    public class SettingDifference
    {
        private string _Step = "behavior";
        private string _Setting = "";

        /// <summary>
        /// Step: behavior, judging, performance or packs. Default behavior.
        /// Not empty.
        /// </summary>
        public string Step
        {
            get { return _Step; }
            set { _Step = Guard.NotBlank(value); }
        }

        /// <summary>
        /// Kind of scope, for example dimension, or null for the whole step.
        /// </summary>
        public string? Scope { get; set; }

        /// <summary>
        /// Name of the dimension, sub-dimension or template, or null for the whole step.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Setting, for example temperature, or judgeModel for the model of the judge.
        /// Not null.
        /// </summary>
        public string Setting
        {
            get { return _Setting; }
            set { _Setting = Guard.NotNull(value); }
        }

        /// <summary>
        /// Value in the baseline, or null when not set.
        /// </summary>
        public string? Baseline { get; set; }

        /// <summary>
        /// Value in the candidate, or null when not set.
        /// </summary>
        public string? Candidate { get; set; }

        /// <summary>
        /// Whether the setting can change scores. Default true.
        /// </summary>
        public bool AffectsResults { get; set; } = true;

        /// <summary>
        /// The scope in words, for example behavior dimension honesty.
        /// </summary>
        /// <returns>Text.</returns>
        public string Where()
        {
            return new ResolvedSettingInfo { Step = Step, Scope = Scope, Name = Name }.Where();
        }
    }
}
