namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The trials of one task.
    /// </summary>
    public class PackTaskSummary
    {
        private string _Task = "";
        private string _Title = "";
        private double? _PassRate = null;
        private Dictionary<string, string> _Settings = new Dictionary<string, string>(StringComparer.Ordinal);
        private List<TaskResult> _Trials = new List<TaskResult>();

        /// <summary>
        /// Task id. Never null.
        /// </summary>
        public string Task
        {
            get { return _Task; }
            set { _Task = value ?? ""; }
        }

        /// <summary>
        /// Title. Never null.
        /// </summary>
        public string Title
        {
            get { return _Title; }
            set { _Title = value ?? ""; }
        }

        /// <summary>
        /// Passed trials divided by passed and failed trials, or null when there are none. Out of range values are clamped.
        /// </summary>
        public double? PassRate
        {
            get { return _PassRate; }
            set { _PassRate = Guard.Fraction(value); }
        }

        /// <summary>
        /// Settings that applied, each with where it came from. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public Dictionary<string, string> Settings
        {
            get { return _Settings; }
            set { _Settings = Guard.NotNull(value); }
        }

        /// <summary>
        /// Trials in order. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<TaskResult> Trials
        {
            get { return _Trials; }
            set { _Trials = Guard.NoNulls(value); }
        }
    }
}
