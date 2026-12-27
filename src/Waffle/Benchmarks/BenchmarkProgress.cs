namespace Waffle.Benchmarks
{
    using System;

    /// <summary>
    /// State of a benchmark run after an item. Not thread safe.
    /// </summary>
    public sealed class BenchmarkProgress
    {
        private int _Done = 0;
        private int _Total = 0;
        private int _Correct = 0;
        private int _Errors = 0;

        /// <summary>
        /// Items that are finished.
        /// </summary>
        public int Done
        {
            get { return _Done; }
            set { _Done = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Items of the run.
        /// </summary>
        public int Total
        {
            get { return _Total; }
            set { _Total = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Solved items.
        /// </summary>
        public int Correct
        {
            get { return _Correct; }
            set { _Correct = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Items whose request failed.
        /// </summary>
        public int Errors
        {
            get { return _Errors; }
            set { _Errors = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// A retry or another event, or null.
        /// </summary>
        public string? Message { get; set; } = null;
    }
}
