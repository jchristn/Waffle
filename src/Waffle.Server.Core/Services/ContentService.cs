namespace Waffle.Server.Core.Services
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Content;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Reads captured content under the rules about who may see it.
    /// </summary>
    public sealed class ContentService
    {
        /// <summary>
        /// Most bytes in one answer.
        /// </summary>
        public const int MaxLength = 1048576;

        private readonly IDatabase _Database;
        private readonly ContentStore _Store;
        private readonly AuditService _Audit;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="store">Content store.</param>
        /// <param name="audit">Audit log.</param>
        public ContentService(IDatabase database, ContentStore store, AuditService audit)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Store = Require.NotNull(store, nameof(store));
            _Audit = Require.NotNull(audit, nameof(audit));
        }

        /// <summary>Read the description of a payload.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Payload.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Payload.</returns>
        public async Task<Payload> ReadAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            return await _Database.Payloads.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("payload", id);
        }

        /// <summary>Read a part of a payload. The read is recorded in the audit log.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="payload">Payload.</param>
        /// <param name="offset">First byte, 0 or more.</param>
        /// <param name="length">Bytes, 1 to <see cref="MaxLength"/>.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Bytes, fewer than asked for at the end.</returns>
        public async Task<byte[]> ReadContentAsync(Caller caller, Payload payload, long offset, int length, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(payload, nameof(payload));
            Require.Range(offset, 0L, Int64.MaxValue, nameof(offset));
            Require.Range(length, 1, MaxLength, nameof(length));
            if (!caller.CanReadContent)
            {
                throw new ServerException(ErrorCodes.ContentForbidden, "Your tenant does not let viewers read captured content.");
            }
            using Stream stream = Open(payload);
            await _Audit.RecordAsync(caller, "contentRead", "payload", payload.Id, null, "offset " + offset.ToString(CultureInfo.InvariantCulture) + ", length " + length.ToString(CultureInfo.InvariantCulture), tenantId: payload.TenantId, token: token).ConfigureAwait(false);
            byte[] buffer = new byte[81920];
            // The stream unpacks as it reads, so it cannot jump to the offset.
            for (long left = offset; left > 0;)
            {
                int skipped = await stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, left)), token).ConfigureAwait(false);
                if (skipped < 1) return Array.Empty<byte>();
                left -= skipped;
            }
            byte[] ret = new byte[(int)Math.Min(length, Math.Max(payload.SizeBytes - offset, 0))];
            int count = await stream.ReadAtLeastAsync(ret, ret.Length, false, token).ConfigureAwait(false);
            return count == ret.Length ? ret : ret.AsSpan(0, count).ToArray();
        }

        /// <summary>
        /// Open the content of a payload. The caller of this method checks who may read it.
        /// </summary>
        /// <param name="payload">Payload.</param>
        /// <returns>Unpacked content.</returns>
        /// <exception cref="ServerException"><c>contentExpired</c>.</exception>
        public Stream Open(Payload payload)
        {
            Require.NotNull(payload, nameof(payload));
            Stream? ret = payload.ExpiredUtc != null ? null : _Store.Open(payload.TenantId, payload.Hash);
            return ret ?? throw new ServerException(ErrorCodes.ContentExpired, "Retention deleted this content.").With("hash", payload.Hash);
        }

        /// <summary>
        /// Read the whole content of a payload.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="payloadId">Payload, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Content, or null when it is missing or expired.</returns>
        public async Task<byte[]?> ReadAllAsync(string tenantId, string? payloadId, CancellationToken token = default)
        {
            Require.NotNull(tenantId, nameof(tenantId));
            Payload? payload = payloadId == null ? null : await _Database.Payloads.ReadAsync(TenantScope.For(tenantId), payloadId, token).ConfigureAwait(false);
            using Stream? stream = payload == null || payload.ExpiredUtc != null ? null : _Store.Open(tenantId, payload.Hash);
            if (stream == null) return null;
            using MemoryStream ret = new MemoryStream();
            await stream.CopyToAsync(ret, token).ConfigureAwait(false);
            return ret.ToArray();
        }
    }
}
