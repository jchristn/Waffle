namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// A setting with its value and origin.
    /// </summary>
    public class ResolvedSetting
    {
        private string _Step = "";
        private string _Name = "";
        private string _Group = "";
        private string _Origin = "";

        /// <summary>
        /// <c>behavior</c>, <c>judging</c>, <c>performance</c> or <c>packs</c>.
        /// </summary>
        public string Step
        {
            get { return _Step; }
            set { _Step = value ?? ""; }
        }

        /// <summary>
        /// Scope it was resolved for. Null means the whole step.
        /// </summary>
        public string? Scope { get; set; }

        /// <summary>
        /// Setting name.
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
        /// Value as text. Null means not set.
        /// </summary>
        public string? Value { get; set; }

        /// <summary>
        /// Code of the place the value came from, one of <see cref="Runs.SettingOrigins"/>. Default empty.
        /// </summary>
        public string Origin
        {
            get { return _Origin; }
            set { _Origin = value ?? ""; }
        }

        /// <summary>
        /// Name of the dimension, sub-dimension, template, probe, pack or task the value was set for, or null. Default null.
        /// </summary>
        public string? OriginName { get; set; }

        /// <summary>
        /// Unit.
        /// </summary>
        public string? Unit { get; set; }

        /// <summary>
        /// Whether it can change scores.
        /// </summary>
        public bool AffectsResults { get; set; } = false;
    }
}
