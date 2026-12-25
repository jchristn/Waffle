namespace Waffle.Configuration
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A named set of run settings: defaults for the run, then overrides for each step, dimension, sub-dimension,
    /// template, probe, pack or task. The narrowest scope that gives a setting wins, one setting at a time. Read and
    /// write it with RunProfileJson.
    /// </summary>
    public class RunProfile
    {
        private string _SchemaVersion = "1.0";
        private string _Name = "";
        private List<string>? _Selection = null;
        private RunSettings _Defaults = new RunSettings();
        private Dictionary<RunStepEnum, StepProfile> _Steps = new Dictionary<RunStepEnum, StepProfile>();

        /// <summary>
        /// Schema version. Always 1.0.
        /// </summary>
        public string SchemaVersion
        {
            get { return _SchemaVersion; }
            set { _SchemaVersion = value == "1.0" ? value : throw new ArgumentException("SchemaVersion must be 1.0.", nameof(SchemaVersion)); }
        }

        /// <summary>
        /// Name.
        /// Not empty.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Guard.NotBlank(value); }
        }

        /// <summary>
        /// What the profile is for, or null.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// What to select (dimensions, groups or template ids), or null to leave the request's selection.
        /// Contains no null.
        /// </summary>
        public List<string>? Selection
        {
            get { return _Selection; }
            set { _Selection = value == null ? null : Guard.NoNulls(value); }
        }

        /// <summary>
        /// Settings for the whole run.
        /// Not null.
        /// </summary>
        public RunSettings Defaults
        {
            get { return _Defaults; }
            set { _Defaults = Guard.NotNull(value); }
        }

        /// <summary>
        /// Settings by step.
        /// Not null.
        /// </summary>
        public Dictionary<RunStepEnum, StepProfile> Steps
        {
            get { return _Steps; }
            set { _Steps = Guard.NotNull(value); }
        }

        /// <summary>
        /// The settings of a step, created when absent.
        /// </summary>
        /// <param name="step">Step.</param>
        /// <returns>Step settings.</returns>
        public StepProfile Step(RunStepEnum step)
        {
            Guard.Defined(step, nameof(step));
            StepProfile? s;
            if (!Steps.TryGetValue(step, out s) || s == null) Steps[step] = s = new StepProfile();
            return s;
        }
    }
}
