namespace Waffle.Server.Core.Content
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Security;

    /// <summary>
    /// Stores content on disk and collects its records, so that they go into the same transaction as the rows that refer to
    /// them. Not thread safe.
    /// </summary>
    public sealed class PayloadBatch
    {
        private readonly ContentStore _Store;
        private readonly string _TenantId;
        private readonly string? _RunId;
        private readonly Dictionary<string, Payload> _Payloads = new Dictionary<string, Payload>();
        private readonly Dictionary<string, PayloadReference> _References = new Dictionary<string, PayloadReference>(StringComparer.Ordinal);

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="store">Content store.</param>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="runId">Run the content belongs to, or null.</param>
        public PayloadBatch(ContentStore store, string tenantId, string? runId)
        {
            _Store = Require.NotNull(store, nameof(store));
            _TenantId = Require.NotBlank(tenantId, nameof(tenantId));
            _RunId = runId;
        }

        /// <summary>
        /// Store text.
        /// </summary>
        /// <param name="text">Text. Null and empty text are not stored.</param>
        /// <param name="contentType">Media type.</param>
        /// <param name="sensitivity"><c>content</c>, <c>report</c> or <c>export</c>.</param>
        /// <param name="ownerType">Kind of record that refers to it.</param>
        /// <param name="ownerId">Record that refers to it.</param>
        /// <param name="field">Field that refers to it.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Payload id, or null when there was nothing to store.</returns>
        public async Task<string?> AddAsync(string? text, string contentType, string sensitivity, string ownerType, string ownerId, string field, CancellationToken token = default)
        {
            return String.IsNullOrEmpty(text) ? null : await AddAsync(Encoding.UTF8.GetBytes(text), contentType, sensitivity, ownerType, ownerId, field, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Store bytes.
        /// </summary>
        /// <param name="content">Bytes.</param>
        /// <param name="contentType">Media type.</param>
        /// <param name="sensitivity"><c>content</c>, <c>report</c> or <c>export</c>.</param>
        /// <param name="ownerType">Kind of record that refers to it.</param>
        /// <param name="ownerId">Record that refers to it.</param>
        /// <param name="field">Field that refers to it.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Payload id.</returns>
        public async Task<string> AddAsync(byte[] content, string contentType, string sensitivity, string ownerType, string ownerId, string field, CancellationToken token = default)
        {
            Require.NotNull(content, nameof(content));
            Require.NotNull(contentType, nameof(contentType));
            Require.NotNull(sensitivity, nameof(sensitivity));
            Require.NotNull(ownerType, nameof(ownerType));
            Require.NotNull(ownerId, nameof(ownerId));
            Require.NotNull(field, nameof(field));
            ContentItem item = await _Store.WriteAsync(_TenantId, content, token).ConfigureAwait(false);
            if (!_Payloads.TryGetValue(item.Hash, out Payload? payload))
            {
                // The id follows from the content, so rows can refer to it before it is stored.
                string id = IdOf(item.Hash);
                payload = new Payload { Id = id, TenantId = _TenantId, Hash = item.Hash, SizeBytes = item.SizeBytes, StoredBytes = item.StoredBytes, ContentType = contentType, Sensitivity = sensitivity };
                _Payloads[item.Hash] = payload;
            }
            // The id follows from what refers to what, so a record that is stored again leaves no second reference.
            string reference = Ids.PayloadReference + Tokens.Hash(_TenantId + "|" + ownerType + "|" + ownerId + "|" + field + "|" + payload.Id).Substring(0, 24);
            _References[reference] = new PayloadReference { Id = reference, TenantId = _TenantId, PayloadId = payload.Id, RunId = _RunId, OwnerType = ownerType, OwnerId = ownerId, Field = field };
            return payload.Id;
        }

        /// <summary>
        /// Add the records to a batch.
        /// </summary>
        /// <param name="batch">Batch.</param>
        public void AddTo(WriteBatch batch)
        {
            Require.NotNull(batch, nameof(batch));
            List<Payload> payloads = _Payloads.Values.OrderBy(p => p.Id, StringComparer.Ordinal).ToList();
            // Content stored before, or expired, is present again with a new creation time.
            batch.Step(sql => TableSql.InsertAsync(sql, TableRegistry.For<Payload>(), payloads, " ON CONFLICT (id) DO UPDATE SET expired_utc = NULL, created_utc = excluded.created_utc, stored_bytes = excluded.stored_bytes"));
            List<PayloadReference> references = _References.Values.OrderBy(r => r.Id, StringComparer.Ordinal).ToList();
            // The newest reference of a field counts, so one that is stored again becomes the newest.
            batch.Step(sql => TableSql.InsertAsync(sql, TableRegistry.For<PayloadReference>(), references, " ON CONFLICT (id) DO UPDATE SET created_utc = excluded.created_utc, run_id = excluded.run_id"));
        }

        /// <summary>
        /// Id that a text has or would have as a payload.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Payload id.</returns>
        internal string IdOfText(string text)
        {
            return IdOf(FileSet.HashOf(Encoding.UTF8.GetBytes(Require.NotNull(text, nameof(text)))));
        }

        private string IdOf(string hash)
        {
            return Ids.Payload + Tokens.Hash(_TenantId + "|" + hash).Substring(0, 24);
        }
    }
}
