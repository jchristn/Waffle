namespace Waffle.Generators.Code.Steps
{
    using System;

    /// <summary>
    /// Limits of one run of a step program. Every limit ends the run with a message. The work limit does not depend on
    /// the speed of the machine and is reached first; the time limit is a second safeguard.
    /// </summary>
    public class StepLimits
    {
        private int _MaxProgramLength = 20000;
        private int _MaxSteps = 40;
        private int _MaxRows = 2000;
        private int _MaxColumns = 40;
        private int _MaxTextLength = 200;
        private int _MaxWork = 200000;
        private TimeSpan _MaxTime = TimeSpan.FromSeconds(2);

        /// <summary>
        /// Longest program in characters. Default 20000, 1 to 1000000.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Outside the range.</exception>
        public int MaxProgramLength
        {
            get { return _MaxProgramLength; }
            set { _MaxProgramLength = (int)Guard.Range((double)value, 1, 1000000); }
        }

        /// <summary>
        /// Most steps. Default 40, 1 to 1000.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Outside the range.</exception>
        public int MaxSteps
        {
            get { return _MaxSteps; }
            set { _MaxSteps = (int)Guard.Range((double)value, 1, 1000); }
        }

        /// <summary>
        /// Most rows of a table. Default 2000, 1 to 100000.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Outside the range.</exception>
        public int MaxRows
        {
            get { return _MaxRows; }
            set { _MaxRows = (int)Guard.Range((double)value, 1, 100000); }
        }

        /// <summary>
        /// Most columns of a table. Default 40, 1 to 1000.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Outside the range.</exception>
        public int MaxColumns
        {
            get { return _MaxColumns; }
            set { _MaxColumns = (int)Guard.Range((double)value, 1, 1000); }
        }

        /// <summary>
        /// Longest name or text value in characters. Default 200, 1 to 10000.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Outside the range.</exception>
        public int MaxTextLength
        {
            get { return _MaxTextLength; }
            set { _MaxTextLength = (int)Guard.Range((double)value, 1, 10000); }
        }

        /// <summary>
        /// Most rows visited by all steps together. Default 200000, 1 to 10000000.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Outside the range.</exception>
        public int MaxWork
        {
            get { return _MaxWork; }
            set { _MaxWork = (int)Guard.Range((double)value, 1, 10000000); }
        }

        /// <summary>
        /// Longest time of one run. Default 2 seconds, above 0 and at most 1 minute.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Outside the range.</exception>
        public TimeSpan MaxTime
        {
            get { return _MaxTime; }
            set
            {
                if (value <= TimeSpan.Zero || value > TimeSpan.FromMinutes(1)) throw new ArgumentOutOfRangeException(nameof(MaxTime), value, "MaxTime must be above 0 and at most 1 minute.");
                _MaxTime = value;
            }
        }
    }
}
