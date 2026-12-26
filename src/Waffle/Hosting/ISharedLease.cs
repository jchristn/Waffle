namespace Waffle.Hosting
{
    using System.Collections.Generic;

    /// <summary>
    /// A lease that knows which runs of the same group it had to wait for. Leases do not have to implement it. Implementations
    /// must be thread safe.
    /// </summary>
    public interface ISharedLease : IConcurrencyLease
    {
        /// <summary>
        /// Ids of runs that held or asked for places of the host when the lease was asked for and had to wait. Only runs with the
        /// same <see cref="ConcurrencyRequest.Group"/> are named, at most 10. Empty when the lease was given at once, and when
        /// other work had no id or belongs to another group or to none. Never null.
        /// </summary>
        IReadOnlyList<string> WaitedFor { get; }
    }
}
