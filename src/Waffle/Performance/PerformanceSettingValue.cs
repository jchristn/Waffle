namespace Waffle.Performance
{
    /// <summary>
    /// A setting in effect for a probe.
    /// </summary>
    public class PerformanceSettingValue
    {
        private string _Probe = "";
        private string _Name = "";
        private string _Value = "";
        private string _Origin = "";

        /// <summary>
        /// Probe name.
        /// Not null; one of PerformanceProbes.All.
        /// </summary>
        public string Probe
        {
            get { return _Probe; }
            set { _Probe = PerformanceProbes.Checked(value, nameof(Probe)); }
        }

        /// <summary>
        /// Setting name, for example repetitions.
        /// Not null.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Guard.NotNull(value); }
        }

        /// <summary>
        /// Value as text.
        /// Not null.
        /// </summary>
        public string Value
        {
            get { return _Value; }
            set { _Value = Guard.NotNull(value); }
        }

        /// <summary>
        /// Where the value came from, for example "default" or "probe latency".
        /// Not null.
        /// </summary>
        public string Origin
        {
            get { return _Origin; }
            set { _Origin = Guard.NotNull(value); }
        }
    }
}
