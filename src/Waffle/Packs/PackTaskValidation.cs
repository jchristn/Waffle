namespace Waffle.Packs
{
    /// <summary>
    /// What validation found out about one task.
    /// </summary>
    public class PackTaskValidation
    {
        private string _Task = "";

        /// <summary>
        /// Task id. Never null.
        /// </summary>
        public string Task
        {
            get { return _Task; }
            set { _Task = value ?? ""; }
        }

        /// <summary>
        /// True when the task needs commands and they were not allowed.
        /// </summary>
        public bool Skipped { get; set; }

        /// <summary>
        /// Result of the untouched fixture, which must fail, or null when it was not tried.
        /// </summary>
        public TaskResult? Baseline { get; set; }

        /// <summary>
        /// Result of the reference, which must pass, or null when it was not tried.
        /// </summary>
        public TaskResult? Reference { get; set; }

        /// <summary>
        /// Why it could not run on this computer, or null.
        /// </summary>
        public string? CouldNotRun { get; set; }
    }
}
