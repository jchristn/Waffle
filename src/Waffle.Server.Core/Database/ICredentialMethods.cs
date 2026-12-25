namespace Waffle.Server.Core.Database
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Storage of credentials.
    /// </summary>
    public interface ICredentialMethods : IEntityMethods<Credential>
    {
        /// <summary>
        /// Read a credential by its access key.
        /// </summary>
        /// <param name="accessKey">Access key.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Credential or null.</returns>
        Task<Credential?> ReadByAccessKeyAsync(string accessKey, CancellationToken token = default);

        /// <summary>
        /// Record a use.
        /// </summary>
        /// <param name="id">Credential.</param>
        /// <param name="utc">Time.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task TouchAsync(string id, DateTime utc, CancellationToken token = default);
    }
}
