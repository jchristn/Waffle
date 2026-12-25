namespace Waffle.Server.Core.Jobs
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Waffle.Server.Core.Content;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Deletes what is older than the settings allow. Scores, reports without conversations and pinned runs stay.
    /// </summary>
    public sealed class RetentionJob : IJobHandler
    {
        private readonly IDatabase _Database;
        private readonly ContentStore _Content;
        private readonly RetentionSettings _Settings;
        private readonly LoggingModule _Logging;
        private readonly Func<DateTime> _Clock;

        /// <inheritdoc />
        public string Kind
        {
            get { return "retention"; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="content">Content store.</param>
        /// <param name="settings">Settings, read at every sweep.</param>
        /// <param name="logging">Log.</param>
        /// <param name="clock">Current time in UTC, or null for the system clock.</param>
        public RetentionJob(IDatabase database, ContentStore content, RetentionSettings settings, LoggingModule logging, Func<DateTime>? clock = null)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Content = Require.NotNull(content, nameof(content));
            _Settings = Require.NotNull(settings, nameof(settings));
            _Logging = Require.NotNull(logging, nameof(logging));
            _Clock = clock ?? Require.Now;
        }

        /// <inheritdoc />
        public async Task RunAsync(JobContext context, CancellationToken token)
        {
            Require.NotNull(context, nameof(context));
            DateTime now = _Clock();
            long cancelled = _Settings.PausedRunDays > 0 ? await CancelPausedAsync(now.AddDays(-_Settings.PausedRunDays), token).ConfigureAwait(false) : 0;
            long runs = 0;
            if (_Settings.ContentDays > 0)
            {
                foreach (Run run in await _Database.Runs.ReadContentExpiredAsync(now.AddDays(-_Settings.ContentDays), token).ConfigureAwait(false))
                {
                    if (await _Database.Runs.ExpireContentAsync(run.Id, now, token).ConfigureAwait(false)) runs++;
                }
            }
            long telemetry = _Settings.TelemetryDays > 0 ? await _Database.Runs.DeleteTelemetryAsync(now.AddDays(-_Settings.TelemetryDays), token).ConfigureAwait(false) : 0;
            long history = await DeleteAsync(_Database.RequestHistory, new RequestHistoryEntryFilter(), _Settings.RequestHistoryDays, now, token).ConfigureAwait(false);
            long audit = await DeleteAsync(_Database.AuditEvents, new AuditEventFilter(), _Settings.AuditDays, now, token).ConfigureAwait(false);
            long jobs = _Settings.JobDays > 0 ? await _Database.Jobs.DeleteEndedAsync(now.AddDays(-_Settings.JobDays), token).ConfigureAwait(false) : 0;
            long sessions = await _Database.Sessions.DeleteExpiredAsync(now, token).ConfigureAwait(false);
            long payloads = await SweepAsync(context, now, token).ConfigureAwait(false);
            _Logging.Info("[Retention] " + cancelled + " paused runs cancelled; content of " + runs + " runs, " + telemetry + " telemetry rows, " + history + " requests, " + audit + " audit events, " + jobs + " jobs, " + sessions + " sessions and " + payloads + " payloads deleted");
        }

        private static async Task<long> DeleteAsync<T>(IEntityMethods<T> table, EnumerationQuery filter, int days, DateTime now, CancellationToken token) where T : class, IEntity, new()
        {
            if (days < 1) return 0;
            filter.CreatedBeforeUtc = now.AddDays(-days);
            return await table.DeleteManyAsync(TenantScope.All, filter, token).ConfigureAwait(false);
        }

        // Only paused runs: nothing works on them, while a run that waits for a runner may still go on there.
        private async Task<long> CancelPausedAsync(DateTime before, CancellationToken token)
        {
            List<RunStateEnum> paused = new List<RunStateEnum> { RunStateEnum.Paused };
            long ret = 0;
            foreach (Run run in await _Database.Runs.ReadByStatesAsync(paused, token).ConfigureAwait(false))
            {
                if (run.Pinned || run.UpdatedUtc >= before) continue;
                // Null when someone continued it in the meantime.
                if (await _Database.Runs.TransitionAsync(run.Id, paused, RunStateEnum.Cancelled, false, token).ConfigureAwait(false) == null) continue;
                _Logging.Info("[Retention] run " + run.Id + " was paused since " + run.UpdatedUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " and is cancelled");
                ret++;
            }
            return ret;
        }

        private async Task<long> SweepAsync(JobContext context, DateTime now, CancellationToken token)
        {
            // An hour gives content time to get its reference after it was written.
            DateTime before = now.AddHours(-1);
            long ret = 0;
            while (true)
            {
                List<Payload> found = await _Database.Payloads.ReadUnreferencedAsync(before, token).ConfigureAwait(false);
                long deleted = 0;
                foreach (Payload payload in found)
                {
                    if (!await _Database.Payloads.ExpireAsync(payload.Id, token).ConfigureAwait(false)) continue;
                    if (await _Content.DeleteAsync(payload.TenantId, payload.Hash, before, token).ConfigureAwait(false)) deleted++;
                    // The same content was written again a moment ago, and its new reference is on the way.
                    else await _Database.Payloads.RestoreAsync(new List<string> { payload.Id }, token).ConfigureAwait(false);
                }
                ret += deleted;
                context.Progress(ret, null);
                if (found.Count < 1000 || deleted < 1) return ret;
            }
        }
    }
}
