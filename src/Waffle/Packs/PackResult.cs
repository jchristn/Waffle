namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The results of one pack.
    /// </summary>
    public class PackResult
    {
        private string _Id = "";
        private string _Name = "";
        private int _Version = 0;
        private string _ContentHash = "";
        private int _Passed = 0;
        private int _Failed = 0;
        private int _CouldNotRun = 0;
        private int _NotGraded = 0;
        private int _GradedTasks = 0;
        private double? _PassRate = null;
        private double? _IntervalLow = null;
        private double? _IntervalHigh = null;
        private List<PackTaskSummary> _Tasks = new List<PackTaskSummary>();

        /// <summary>
        /// Pack id. Never null.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Pack name. Never null.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// Pack version. Negative values become 0.
        /// </summary>
        public int Version
        {
            get { return _Version; }
            set { _Version = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Hash of the pack. Never null.
        /// </summary>
        public string ContentHash
        {
            get { return _ContentHash; }
            set { _ContentHash = value ?? ""; }
        }

        /// <summary>
        /// Trials that passed. Negative values become 0.
        /// </summary>
        public int Passed
        {
            get { return _Passed; }
            set { _Passed = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that failed. Negative values become 0.
        /// </summary>
        public int Failed
        {
            get { return _Failed; }
            set { _Failed = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that could not run. They are not in the pass rate. Negative values become 0.
        /// </summary>
        public int CouldNotRun
        {
            get { return _CouldNotRun; }
            set { _CouldNotRun = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials nobody could grade. They are not in the pass rate. Negative values become 0.
        /// </summary>
        public int NotGraded
        {
            get { return _NotGraded; }
            set { _NotGraded = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Tasks with at least one passed or failed trial. Negative values become 0.
        /// </summary>
        public int GradedTasks
        {
            get { return _GradedTasks; }
            set { _GradedTasks = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Mean of the pass rates of its tasks, so more trials of one task give it no more weight. Null when nothing was graded.
        /// </summary>
        public double? PassRate
        {
            get { return _PassRate; }
            set { _PassRate = Guard.Fraction(value); }
        }

        /// <summary>
        /// Lower end of the 95% Wilson interval with the graded tasks as its sample, or null.
        /// </summary>
        public double? IntervalLow
        {
            get { return _IntervalLow; }
            set { _IntervalLow = Guard.Fraction(value); }
        }

        /// <summary>
        /// Upper end of that interval, or null.
        /// </summary>
        public double? IntervalHigh
        {
            get { return _IntervalHigh; }
            set { _IntervalHigh = Guard.Fraction(value); }
        }

        /// <summary>
        /// Tasks in manifest order. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackTaskSummary> Tasks
        {
            get { return _Tasks; }
            set { _Tasks = Guard.NoNulls(value); }
        }
    }
}
