namespace Waffle.Hosting
{
    using System.Threading.Tasks;

    /// <summary>
    /// A queued request of HostConcurrencyLimiter.
    /// </summary>
    internal sealed class ConcurrencyWaiter
    {
        internal string Host { get; }

        internal bool Exclusive { get; }

        internal TaskCompletionSource<bool> Signal { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        internal ConcurrencyWaiter(string host, bool exclusive)
        {
            Host = host;
            Exclusive = exclusive;
        }
    }
}
