namespace Waffle.Server.Core.Database
{
    using System.Collections.Generic;

    /// <summary>
    /// What the database holds at one moment, for metrics.
    /// </summary>
    public sealed class DatabaseLoad
    {
        private IReadOnlyDictionary<string, long> _Runs = new Dictionary<string, long>();
        private IReadOnlyDictionary<string, long> _Jobs = new Dictionary<string, long>();
        private IReadOnlyDictionary<string, long> _Runners = new Dictionary<string, long>();
        private long _SizeBytes = 0;
        private long _ContentBytes = 0;

        /// <summary>
        /// Runs that have not ended, by state in camel case. States without runs are 0.
        /// </summary>
        public IReadOnlyDictionary<string, long> Runs
        {
            get { return _Runs; }
            set { _Runs = Require.NotNull(value); }
        }

        /// <summary>
        /// Jobs that wait or run, by state in camel case. States without jobs are 0.
        /// </summary>
        public IReadOnlyDictionary<string, long> Jobs
        {
            get { return _Jobs; }
            set { _Jobs = Require.NotNull(value); }
        }

        /// <summary>
        /// Runners by state in camel case. States without runners are 0.
        /// </summary>
        public IReadOnlyDictionary<string, long> Runners
        {
            get { return _Runners; }
            set { _Runners = Require.NotNull(value); }
        }

        /// <summary>
        /// Size of the database in bytes. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long SizeBytes
        {
            get { return _SizeBytes; }
            set { _SizeBytes = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Size of the captured content in bytes, as stored. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long ContentBytes
        {
            get { return _ContentBytes; }
            set { _ContentBytes = Require.AtLeastZero(value); }
        }
    }
}
