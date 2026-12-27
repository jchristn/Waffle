namespace Waffle.Server.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Groups of run states.
    /// </summary>
    public static class RunStates
    {
        /// <summary>
        /// Work is over. A resume may still start it again.
        /// </summary>
        public static IReadOnlyList<RunStateEnum> Ended { get; } = new List<RunStateEnum> { RunStateEnum.Completed, RunStateEnum.Incomplete, RunStateEnum.Failed, RunStateEnum.Cancelled };

        /// <summary>
        /// An executor holds the run.
        /// </summary>
        public static IReadOnlyList<RunStateEnum> Active { get; } = new List<RunStateEnum> { RunStateEnum.Running, RunStateEnum.Pausing, RunStateEnum.Cancelling };

        /// <summary>
        /// Waiting to start.
        /// </summary>
        public static IReadOnlyList<RunStateEnum> Waiting { get; } = new List<RunStateEnum> { RunStateEnum.Queued, RunStateEnum.WaitingForRunner };

        /// <summary>
        /// Has not ended: every state that is not in <see cref="Ended" />.
        /// </summary>
        public static IReadOnlyList<RunStateEnum> Open { get; } = Enum.GetValues<RunStateEnum>().Where(s => !Ended.Contains(s)).ToList();

        /// <summary>
        /// Ended without all of its results.
        /// </summary>
        public static IReadOnlyList<RunStateEnum> Unsuccessful { get; } = new List<RunStateEnum> { RunStateEnum.Failed, RunStateEnum.Incomplete };

        /// <summary>
        /// States of a group.
        /// </summary>
        /// <param name="group">Group.</param>
        /// <returns>States.</returns>
        public static IReadOnlyList<RunStateEnum> Of(RunStateGroupEnum group)
        {
            return Require.Defined(group, nameof(group)) == RunStateGroupEnum.Open ? Open : Unsuccessful;
        }

        /// <summary>
        /// Can be resumed.
        /// </summary>
        public static IReadOnlyList<RunStateEnum> Resumable { get; } = new List<RunStateEnum> { RunStateEnum.Paused, RunStateEnum.Incomplete, RunStateEnum.Failed, RunStateEnum.Cancelled };
    }
}
