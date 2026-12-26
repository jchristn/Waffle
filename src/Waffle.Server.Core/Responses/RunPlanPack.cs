namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// Planned size of one task pack.
    /// </summary>
    public class RunPlanPack
    {
        private string _PackId = "";
        private string _Name = "";
        private int _Tasks = 0;
        private long _Trials = 0;

        /// <summary>
        /// Pack. Not null. Default empty.
        /// </summary>
        public string PackId
        {
            get { return _PackId; }
            set { _PackId = Require.NotNull(value); }
        }

        /// <summary>
        /// Name. Not null. Default empty.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Require.NotNull(value); }
        }

        /// <summary>
        /// Tasks that are turned on. Minimum 0. Default 0.
        /// </summary>
        public int Tasks
        {
            get { return _Tasks; }
            set { _Tasks = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials of these tasks. Minimum 0. Default 0.
        /// </summary>
        public long Trials
        {
            get { return _Trials; }
            set { _Trials = Require.AtLeastZero(value); }
        }
    }
}
