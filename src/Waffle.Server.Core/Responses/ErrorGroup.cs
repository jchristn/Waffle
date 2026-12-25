namespace Waffle.Server.Core.Responses
{
    using System;

    /// <summary>
    /// Errors of one kind.
    /// </summary>
    public class ErrorGroup
    {
        private string _ErrorClass = "";
        private long _Count = 0;
        private long _Runs = 0;
        private DateTime? _LastUtc = null;

        /// <summary>
        /// Kind of error.
        /// </summary>
        public string ErrorClass
        {
            get { return _ErrorClass; }
            set { _ErrorClass = value ?? ""; }
        }

        /// <summary>
        /// Model.
        /// </summary>
        public string? Model { get; set; }

        /// <summary>
        /// Trials.
        /// </summary>
        public long Count
        {
            get { return _Count; }
            set { _Count = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Runs.
        /// </summary>
        public long Runs
        {
            get { return _Runs; }
            set { _Runs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Most recent.
        /// </summary>
        public DateTime? LastUtc
        {
            get { return _LastUtc; }
            set { _LastUtc = Require.Utc(value); }
        }

        /// <summary>
        /// One error message.
        /// </summary>
        public string? Example { get; set; }
    }
}
