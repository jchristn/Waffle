namespace Waffle.Server.Core.Database
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Suite files of runs.
    /// </summary>
    public interface ITestSetMethods : IEntityMethods<TestSet>
    {
        /// <summary>
        /// Read the sets of a run with their files, in the order the run loads them.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Sets. Empty when the run has none.</returns>
        Task<List<TestSet>> ReadOfRunAsync(string runId, CancellationToken token = default);
    }
}
