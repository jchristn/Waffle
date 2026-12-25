namespace Waffle.Hosting
{
    using System;

    /// <summary>
    /// A lease that says what the limiter could promise. Leases do not have to implement it; an IDisposable is enough.
    /// </summary>
    public interface IConcurrencyLease : IDisposable
    {
        /// <summary>
        /// True when no other work of the limiter runs on the host while the lease is held, false when other work may, and
        /// null when the limiter does not know. A limiter that cannot honor ConcurrencyRequest.Exclusive returns false; a
        /// performance measurement then warns that its times may include other work.
        /// </summary>
        bool? Exclusive { get; }
    }
}
