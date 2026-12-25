namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Channels;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Records requests in the background. When the queue is full, entries are dropped and counted instead of slowing down
    /// requests.
    /// </summary>
    public sealed class RequestHistoryService
    {
        private const int _BatchSize = 200;
        private readonly IDatabase _Database;
        private readonly LoggingModule _Logging;
        private readonly Channel<RequestHistoryEntry> _Queue = Channel.CreateBounded<RequestHistoryEntry>(new BoundedChannelOptions(10000) { SingleReader = true });
        private Task? _Worker = null;
        private long _Dropped = 0;
        private long _Pending = 0;

        /// <summary>
        /// Entries that were not recorded.
        /// </summary>
        public long Dropped
        {
            get { return Interlocked.Read(ref _Dropped); }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="logging">Log.</param>
        public RequestHistoryService(IDatabase database, LoggingModule logging)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Logging = Require.NotNull(logging, nameof(logging));
        }

        /// <summary>
        /// Start recording.
        /// </summary>
        public void Start()
        {
            _Worker ??= Task.Run(WorkAsync);
        }

        /// <summary>
        /// Store what is queued and stop.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            _Queue.Writer.TryComplete();
            if (_Worker != null) await _Worker.ConfigureAwait(false);
        }

        /// <summary>
        /// Queue an entry. Never waits.
        /// </summary>
        /// <param name="entry">Entry with secrets already removed.</param>
        public void Enqueue(RequestHistoryEntry entry)
        {
            Require.NotNull(entry, nameof(entry));
            Interlocked.Increment(ref _Pending);
            if (_Queue.Writer.TryWrite(entry)) return;
            Interlocked.Decrement(ref _Pending);
            Interlocked.Increment(ref _Dropped);
        }

        /// <summary>
        /// Wait until everything queued so far is stored.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task FlushAsync(CancellationToken token = default)
        {
            while (Interlocked.Read(ref _Pending) > 0) await Task.Delay(10, token).ConfigureAwait(false);
        }

        /// <summary>List requests.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public Task<EnumerationResult<RequestHistoryEntry>> ListAsync(Caller caller, RequestHistoryEntryFilter filter, CancellationToken token = default)
        {
            Require.NotNull(filter, nameof(filter));
            Require.NotNull(caller, nameof(caller));
            return _Database.RequestHistory.EnumerateAsync(caller.Scope, filter, false, token);
        }

        /// <summary>Read a request.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Request history id.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Request with headers and bodies.</returns>
        public async Task<RequestHistoryEntry> ReadAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            return await _Database.RequestHistory.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("request", id);
        }

        /// <summary>Count requests over time.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="query">Range and filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Summary.</returns>
        public Task<RequestHistorySummary> SummarizeAsync(Caller caller, RequestHistorySummaryQuery query, CancellationToken token = default)
        {
            Require.NotNull(query, nameof(query));
            Require.NotNull(caller, nameof(caller));
            return _Database.RequestHistory.SummarizeAsync(caller.Scope, query, token);
        }

        /// <summary>Delete a request.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Request history id.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DeleteAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            if (!await _Database.RequestHistory.DeleteAsync(caller.Scope, id, token).ConfigureAwait(false)) throw ServerException.NotFound("request", id);
        }

        /// <summary>Delete every request that matches a filter.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter with at least one condition.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Count.</returns>
        public async Task<DeletedResponse> DeleteManyAsync(Caller caller, RequestHistoryEntryFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            bool any = filter.CreatedAfterUtc != null || filter.CreatedBeforeUtc != null || filter.Search != null || filter.UserId != null || filter.Method != null || filter.StatusCode != null
                || filter.RequestId != null || filter.TraceId != null || filter.MinStatusCode != null || filter.MaxStatusCode != null;
            if (!any) throw ServerException.Invalid("filter", "required", "Send at least one filter.");
            return new DeletedResponse { DeletedCount = await _Database.RequestHistory.DeleteManyAsync(caller.Scope, filter, token).ConfigureAwait(false) };
        }

        private async Task WorkAsync()
        {
            while (await _Queue.Reader.WaitToReadAsync().ConfigureAwait(false))
            {
                List<RequestHistoryEntry> batch = new List<RequestHistoryEntry>();
                while (batch.Count < _BatchSize && _Queue.Reader.TryRead(out RequestHistoryEntry? entry)) batch.Add(entry);
                try
                {
                    await _Database.RequestHistory.CreateManyAsync(batch, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception e) when (e is ServerException || e is InvalidOperationException)
                {
                    Interlocked.Add(ref _Dropped, batch.Count);
                    _Logging.Warn("[RequestHistory] " + batch.Count + " entries were lost: " + e.Message);
                }
                Interlocked.Add(ref _Pending, -batch.Count);
            }
        }
    }
}
