namespace Waffle.Packs
{
    using System;
    using Waffle.Execution;
    using Waffle.Judging;

    /// <summary>
    /// How the requests to the judge of a pack evaluation are sent and limited. Immutable.
    /// </summary>
    internal sealed class PackJudging
    {
        internal RequestPolicy Policy { get; }

        /// <summary>
        /// Creates the room of one judge call in the limits, or null when they do not count the judge.
        /// </summary>
        internal Func<JudgeAllowance>? Allowances { get; }

        internal PackJudging(RequestPolicy policy, Func<JudgeAllowance>? allowances)
        {
            Policy = Guard.NotNull(policy, nameof(policy));
            Allowances = allowances;
        }
    }
}
