namespace Waffle.Server.Core.Runners
{
    /// <summary>
    /// How far the trace of a lease is stored as rows, so that a server that restarts does not write those rows again.
    /// </summary>
    internal sealed class RunnerTraceMark
    {
        private long _Position = 0;
        private int _Unreadable = 0;

        /// <summary>
        /// Last message whose records are stored. Default 0, which is none. At least 0.
        /// </summary>
        public long Position
        {
            get { return _Position; }
            set { _Position = Require.Range(value, 0, long.MaxValue, nameof(Position)); }
        }

        /// <summary>
        /// Trace records up to there that could not be read or stored. Default 0. At least 0.
        /// </summary>
        public int Unreadable
        {
            get { return _Unreadable; }
            set { _Unreadable = Require.Range(value, 0, int.MaxValue, nameof(Unreadable)); }
        }
    }
}
