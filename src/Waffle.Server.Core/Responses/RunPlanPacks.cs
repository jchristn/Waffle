namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// What the packs step of a run would do.
    /// </summary>
    public class RunPlanPacks
    {
        private int _Tasks = 0;
        private long _Trials = 0;
        private List<RunPlanPack> _Packs = new List<RunPlanPack>();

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

        /// <summary>
        /// Size by pack. Not null. Default empty.
        /// </summary>
        public List<RunPlanPack> Packs
        {
            get { return _Packs; }
            set { _Packs = Require.NoNulls(value); }
        }
    }
}
