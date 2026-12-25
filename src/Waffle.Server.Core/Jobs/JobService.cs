namespace Waffle.Server.Core.Jobs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Waffle.Exceptions;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Events;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Services;

    /// <summary>
    /// Queues background work and runs it. A lease in the database keeps two servers from doing the same job, and lets
    /// another worker take over a job whose server stopped.
    /// </summary>
    public sealed class JobService
    {
        private const int _Workers = 2;
        private readonly IDatabase _Database;
        private readonly EventHub _Events;
        private readonly ServerMetrics _Metrics;
        private readonly LoggingModule _Logging;
        private readonly TimeSpan _Lease;
        private readonly Dictionary<string, IJobHandler> _Handlers = new Dictionary<string, IJobHandler>();
        private readonly SemaphoreSlim _Signal = new SemaphoreSlim(0);
        private readonly CancellationTokenSource _Stop = new CancellationTokenSource();
        private readonly List<Task> _Tasks = new List<Task>();

        /// <summary>
        /// Kinds of jobs that have a handler.
        /// </summary>
        public IReadOnlyCollection<string> Kinds
        {
            get { return _Handlers.Keys; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="events">Events.</param>
        /// <param name="metrics">Metrics.</param>
        /// <param name="logging">Log.</param>
        /// <param name="leaseSeconds">Seconds a job stays with a server that stopped responding. Minimum 1, maximum 3600.</param>
        public JobService(IDatabase database, EventHub events, ServerMetrics metrics, LoggingModule logging, double leaseSeconds = 60)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Events = Require.NotNull(events, nameof(events));
            _Metrics = Require.NotNull(metrics, nameof(metrics));
            _Logging = Require.NotNull(logging, nameof(logging));
            _Lease = TimeSpan.FromSeconds(Require.Range(leaseSeconds, 1.0, 3600.0, nameof(leaseSeconds))!.Value);
        }

        /// <summary>
        /// Add a handler before starting.
        /// </summary>
        /// <param name="handler">Handler.</param>
        public void Register(IJobHandler handler)
        {
            Require.NotNull(handler, nameof(handler));
            _Handlers.Add(handler.Kind, handler);
        }

        /// <summary>
        /// Start working.
        /// </summary>
        public void Start()
        {
            for (int i = 0; i < _Workers; i++)
            {
                string owner = _Events.InstanceId + "." + i;
                _Tasks.Add(Task.Run(() => WorkAsync(owner)));
            }
        }

        /// <summary>
        /// Stop working. Jobs in progress go back to the queue.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            await _Stop.CancelAsync().ConfigureAwait(false);
            await Task.WhenAll(_Tasks).ConfigureAwait(false);
        }

        /// <summary>
        /// Queue a job. A job with the same purpose that has not ended is returned instead of a second one.
        /// </summary>
        /// <param name="job">Job.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Queued job.</returns>
        public async Task<Job> EnqueueAsync(Job job, CancellationToken token = default)
        {
            Require.NotNull(job, nameof(job));
            if (!_Handlers.ContainsKey(job.Kind)) throw new InvalidOperationException("No handler does jobs of the kind " + job.Kind + ".");
            Job? active = job.PurposeKey == null ? null : await _Database.Jobs.ReadActiveAsync(job.PurposeKey, token).ConfigureAwait(false);
            if (active != null) return active;
            await _Database.Jobs.CreateAsync(job, token).ConfigureAwait(false);
            Publish(job);
            _Signal.Release();
            return job;
        }

        /// <summary>List jobs.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public Task<EnumerationResult<Job>> ListAsync(Caller caller, JobFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            return _Database.Jobs.EnumerateAsync(Require.NotNull(caller, nameof(caller)).Scope, filter, false, token);
        }

        /// <summary>Read a job.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Job.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Job.</returns>
        public async Task<Job> ReadAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            return await _Database.Jobs.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("job", id);
        }

        /// <summary>Cancel a job.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Job.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Job.</returns>
        public async Task<Job> CancelAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Job job = await ReadAsync(caller, id, token).ConfigureAwait(false);
            Job? ret = await _Database.Jobs.CancelAsync(id, token).ConfigureAwait(false);
            if (ret == null) throw ServerException.InvalidState(ServerJson.EnumText(job.State), "The job has ended.");
            Publish(ret);
            return ret;
        }

        /// <summary>Queue a failed or cancelled job again.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Job.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Job.</returns>
        public async Task<Job> RetryAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Job job = await ReadAsync(caller, id, token).ConfigureAwait(false);
            Job? ret = await _Database.Jobs.RequeueAsync(id, token).ConfigureAwait(false);
            if (ret == null) throw ServerException.InvalidState(ServerJson.EnumText(job.State), "Only a failed or cancelled job can be queued again.");
            Publish(ret);
            _Signal.Release();
            return ret;
        }

        private void Publish(Job job)
        {
            _Events.Publish("job.updated", job.TenantId, job.RunId, job, job.TenantId == null ? RoleEnum.SystemAdministrator : RoleEnum.Viewer);
        }

        private async Task WorkAsync(string owner)
        {
            while (!_Stop.IsCancellationRequested)
            {
                try
                {
                    Job? job = await _Database.Jobs.ClaimAsync(owner, Require.Now().Add(_Lease), _Stop.Token).ConfigureAwait(false);
                    if (job != null) await RunAsync(job, owner).ConfigureAwait(false);
                    else await _Signal.WaitAsync(TimeSpan.FromSeconds(2), _Stop.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (_Stop.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception e)
                {
                    // A database that is away must not end the worker.
                    _Logging.Error("[Jobs] " + e.Message);
                    await Task.Delay(1000).ConfigureAwait(false);
                }
            }
        }

        private async Task RunAsync(Job job, string owner)
        {
            Publish(job);
            JobContext context = new JobContext(job);
            using CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(_Stop.Token);
            Task<bool> renewing = RenewAsync(context, owner, source);
            job.ErrorCode = null;
            job.ErrorMessage = null;
            try
            {
                if (job.CancelRequested) throw new OperationCanceledException();
                // A server that crashes in the same job every time would otherwise try forever.
                if (job.Attempts > job.MaxAttempts) throw new ServerException(ErrorCodes.InternalError, "The server stopped while it worked on this job.");
                if (!_Handlers.TryGetValue(job.Kind, out IJobHandler? handler)) throw new ServerException(ErrorCodes.InternalError, "This server cannot do jobs of the kind " + job.Kind + ".");
                await handler.RunAsync(context, source.Token).ConfigureAwait(false);
                job.State = JobStateEnum.Completed;
            }
            catch (OperationCanceledException) when (source.IsCancellationRequested || job.CancelRequested)
            {
                job.State = _Stop.IsCancellationRequested ? JobStateEnum.Queued : JobStateEnum.Cancelled;
                // Stopping the server is not a failed attempt.
                if (job.State == JobStateEnum.Queued) job.Attempts--;
            }
            catch (Exception e)
            {
                ServerException? known = e as ServerException;
                job.ErrorCode = known?.Code ?? ErrorCodes.InternalError;
                job.ErrorMessage = known != null || e is WaffleException ? e.Message : "Something went wrong. The log has details under the job id.";
                // Wrong input stays wrong, so only failures of the server are tried again.
                job.State = (known == null || known.Status >= 500) && job.Attempts < job.MaxAttempts ? JobStateEnum.Queued : JobStateEnum.Failed;
                _Logging.Warn("[Jobs] " + job.Id + " (" + job.Kind + ") attempt " + job.Attempts + " failed: " + (known != null ? e.Message : e.ToString()));
            }
            await source.CancelAsync().ConfigureAwait(false);
            if (!await renewing.ConfigureAwait(false)) return;
            if (job.State != JobStateEnum.Queued) job.CompletedUtc = Require.Now();
            if (!await _Database.Jobs.FinishAsync(job, owner, CancellationToken.None).ConfigureAwait(false)) return;
            if (job.State != JobStateEnum.Queued) _Metrics.JobEnded(job.Kind, ServerJson.EnumText(job.State));
            Publish(job);
        }

        private async Task<bool> RenewAsync(JobContext context, string owner, CancellationTokenSource source)
        {
            // The lease is renewed three times before it would run out. A cancellation is noticed at the same time, but at least once a second.
            TimeSpan wait = _Lease / 3 < TimeSpan.FromSeconds(1) ? _Lease / 3 : TimeSpan.FromSeconds(1);
            DateTime renewed = Require.Now();
            while (true)
            {
                try
                {
                    await Task.Delay(wait, source.Token).ConfigureAwait(false);
                    Job? stored = await _Database.Jobs.RenewAsync(context.Job, owner, Require.Now().Add(_Lease), source.Token).ConfigureAwait(false);
                    renewed = Require.Now();
                    if (stored == null)
                    {
                        await source.CancelAsync().ConfigureAwait(false);
                        return false;
                    }
                    if (stored.CancelRequested)
                    {
                        context.Job.CancelRequested = true;
                        await source.CancelAsync().ConfigureAwait(false);
                        return true;
                    }
                }
                catch (OperationCanceledException)
                {
                    return true;
                }
                catch (Exception e) when (e is ServerException || e is InvalidOperationException || e is System.Data.Common.DbException)
                {
                    _Logging.Warn("[Jobs] the lease of " + context.Job.Id + " was not renewed: " + e.Message);
                    if (Require.Now() - renewed < _Lease) continue;
                    await source.CancelAsync().ConfigureAwait(false);
                    return false;
                }
            }
        }
    }
}
