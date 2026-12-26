namespace Waffle.Server.Core.Transfer
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Server.Core.Content;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Events;
    using Waffle.Server.Core.Jobs;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Results;
    using Waffle.Server.Core.Runs;

    /// <summary>
    /// Stores an uploaded report as a run.
    /// </summary>
    public sealed class ImportJob : IJobHandler
    {
        /// <summary>
        /// Name of the kind.
        /// </summary>
        public const string KindName = "import";

        private readonly IDatabase _Database;
        private readonly ContentStore _Store;
        private readonly ReportStore _Reports;
        private readonly EventHub _Events;
        private readonly SemaphoreSlim _One = new SemaphoreSlim(1, 1);

        /// <inheritdoc />
        public string Kind
        {
            get { return KindName; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="store">Content store.</param>
        /// <param name="reports">Report store.</param>
        /// <param name="events">Events.</param>
        public ImportJob(IDatabase database, ContentStore store, ReportStore reports, EventHub events)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Store = Require.NotNull(store, nameof(store));
            _Reports = Require.NotNull(reports, nameof(reports));
            _Events = Require.NotNull(events, nameof(events));
        }

        /// <inheritdoc />
        public async Task RunAsync(JobContext context, CancellationToken token)
        {
            Require.NotNull(context, nameof(context));
            ImportInput input = context.Input<ImportInput>();
            string tenantId = context.Job.TenantId ?? throw new InvalidOperationException("An import needs a tenant.");
            // One at a time, so that two uploads of the same report cannot both find that it is new.
            await _One.WaitAsync(token).ConfigureAwait(false);
            try
            {
                Run? existing = await _Database.Runs.ReadByReportHashAsync(tenantId, input.Hash, token).ConfigureAwait(false);
                if (existing != null)
                {
                    context.Job.RunId = existing.Id;
                    context.Progress(1, 1);
                    return;
                }
                byte[] json;
                using (Stream stream = _Store.Open(tenantId, input.Hash) ?? throw new ServerException(ErrorCodes.ContentExpired, "The uploaded file no longer exists. Upload it again."))
                using (MemoryStream memory = new MemoryStream())
                {
                    await stream.CopyToAsync(memory, token).ConfigureAwait(false);
                    json = memory.ToArray();
                }
                EvaluationReport report = ReportStore.Parse(json);
                context.Progress(0, report.Cases.Count);
                DateTime started = Require.Utc(report.StartedUtc);
                Run run = new Run
                {
                    TenantId = tenantId,
                    Name = input.Name ?? ReportStore.NameOf(report),
                    Source = RunSourceEnum.Import,
                    State = report.Complete && PerformanceOutcome.Problem(report) == null ? RunStateEnum.Completed : RunStateEnum.Incomplete,
                    CreatedByUserId = context.Job.CreatedByUserId,
                    StartedUtc = started,
                    CompletedUtc = started.AddMilliseconds(Math.Clamp(report.DurationMs, 0, 315360000000)),
                    DurationMs = report.DurationMs
                };
                await _Reports.StoreAsync(run, report, json, true, null, null, token).ConfigureAwait(false);
                context.Job.RunId = run.Id;
                context.Progress(report.Cases.Count, report.Cases.Count);
                _Events.Publish("run.created", tenantId, run.Id, run);
            }
            finally
            {
                _One.Release();
            }
        }
    }
}
