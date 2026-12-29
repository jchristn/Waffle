namespace Waffle.Runner.Agent
{
    using System;
    using System.Collections.Generic;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Parts of suite files that came for one lease. Not thread safe.
    /// </summary>
    internal sealed class RunnerSuiteUpload
    {
        internal long LeaseEpoch { get; }

        /// <summary>
        /// The parts in UTF-8 by file name. A part that did not come is null.
        /// </summary>
        internal Dictionary<string, byte[]?[]> Files { get; } = new Dictionary<string, byte[]?[]>(StringComparer.Ordinal);

        internal long Bytes { get; set; } = 0;

        /// <summary>
        /// True once the parts went over a limit of the run. Their text is gone then.
        /// </summary>
        internal bool TooLarge { get; set; } = false;

        /// <summary>
        /// When the last part came, as a Stopwatch timestamp.
        /// </summary>
        internal long Touched { get; set; } = 0;

        internal RunnerSuiteUpload(long leaseEpoch)
        {
            LeaseEpoch = RunnerGuard.Range(leaseEpoch, 1, Int64.MaxValue, nameof(leaseEpoch));
        }
    }
}
