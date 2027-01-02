namespace Test.Shared.Server.Support
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// The sample world of a suite, created by the first case that needs it, so that each case can also run alone.
    /// </summary>
    public sealed class SharedSampleWorld
    {
        private readonly Func<ServerHost, SampleWorld, CancellationToken, Task>? _Prepare;
        private SampleWorld? _World = null;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="prepare">Adds what the suite needs beyond the usual records. Null for nothing.</param>
        public SharedSampleWorld(Func<ServerHost, SampleWorld, CancellationToken, Task>? prepare = null)
        {
            _Prepare = prepare;
        }

        /// <summary>
        /// Get the world, and create it when the suite has none yet.
        /// </summary>
        /// <param name="host">Server of the suite.</param>
        /// <param name="ct">Cancellation.</param>
        /// <returns>World.</returns>
        public async Task<SampleWorld> GetAsync(ServerHost host, CancellationToken ct)
        {
            ArgumentNullException.ThrowIfNull(host);
            if (_World == null)
            {
                SampleWorld world = await SampleWorld.CreateAsync(host, ct).ConfigureAwait(false);
                if (_Prepare != null) await _Prepare(host, world, ct).ConfigureAwait(false);
                _World = world;
            }
            return _World;
        }
    }
}
