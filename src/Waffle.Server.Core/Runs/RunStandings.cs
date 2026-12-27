namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Results;

    /// <summary>
    /// Keeps the cases and the scores so far of a run up to date while its trials arrive. It works beside the trace, which never
    /// waits for it, and always from what is stored, so it is right after a pause or a restart too. Thread safe.
    /// </summary>
    internal sealed class RunStandings
    {
        /// <summary>
        /// The lists that it changes.
        /// </summary>
        internal static readonly IReadOnlyList<string> Kinds = new List<string> { "cases", "dimensions", "subdimensions" };

        private static readonly TimeSpan _Interval = TimeSpan.FromSeconds(2);

        /// <summary>
        /// A long run takes longer to add up, and must not keep the database busy with it.
        /// </summary>
        private const int _Rest = 20;

        private readonly RunExecution _Execution;
        private readonly IDatabase _Database;
        private readonly object _Lock = new object();
        private readonly CancellationTokenSource _Stop = new CancellationTokenSource();
        private readonly HashSet<string> _Active = new HashSet<string>(StringComparer.Ordinal);
        private bool _IsStale = false;
        private bool _HasEnded = false;
        private Task? _Work = null;

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="execution">Execution of the run.</param>
        /// <param name="database">Database.</param>
        internal RunStandings(RunExecution execution, IDatabase database)
        {
            _Execution = Require.NotNull(execution, nameof(execution));
            _Database = Require.NotNull(database, nameof(database));
        }

        /// <summary>
        /// Note that a trial began to work.
        /// </summary>
        /// <param name="trialId">Trial.</param>
        internal void Began(string trialId)
        {
            Require.NotBlank(trialId, nameof(trialId));
            lock (_Lock) _Active.Add(trialId);
        }

        /// <summary>
        /// Note that a trial ended.
        /// </summary>
        /// <param name="trialId">Trial.</param>
        internal void Over(string trialId)
        {
            Require.NotBlank(trialId, nameof(trialId));
            lock (_Lock) _Active.Remove(trialId);
        }

        /// <summary>
        /// Note that nothing is at work, because the run starts over.
        /// </summary>
        internal void Forget()
        {
            lock (_Lock) _Active.Clear();
        }

        /// <summary>
        /// Say that rows of the run changed. The scores follow soon.
        /// </summary>
        internal void Changed()
        {
            lock (_Lock)
            {
                if (_HasEnded) return;
                _IsStale = true;
                _Work ??= WorkAsync();
            }
        }

        /// <summary>
        /// Stop, and wait until nothing is written any more.
        /// </summary>
        /// <param name="last">Whether to store how the run stands now, because no report does it.</param>
        /// <returns>Task.</returns>
        internal async Task EndAsync(bool last)
        {
            Task? work;
            lock (_Lock)
            {
                if (_HasEnded) return;
                _HasEnded = true;
                _Active.Clear();
                work = _Work;
            }
            await _Stop.CancelAsync().ConfigureAwait(false);
            if (work != null) await work.ConfigureAwait(false);
            if (last) await TryAsync(CancellationToken.None).ConfigureAwait(false);
        }

        private async Task WorkAsync()
        {
            // The caller holds the lock.
            await Task.Yield();
            while (true)
            {
                lock (_Lock)
                {
                    if (_HasEnded || !_IsStale)
                    {
                        _Work = null;
                        return;
                    }
                    _IsStale = false;
                }
                long began = Stopwatch.GetTimestamp();
                if (!await TryAsync(_Stop.Token).ConfigureAwait(false))
                {
                    lock (_Lock) _IsStale = true;
                }
                TimeSpan rest = Stopwatch.GetElapsedTime(began) * _Rest;
                try
                {
                    await Task.Delay(rest > _Interval ? rest : _Interval, _Stop.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // The next turn of the loop ends.
                }
            }
        }

        /// <summary>
        /// Store how the run stands. A failure must not end the run: the next trial, or the report, brings the scores.
        /// </summary>
        private async Task<bool> TryAsync(CancellationToken token)
        {
            try
            {
                await StoreAsync(token).ConfigureAwait(false);
                return true;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return true;
            }
            catch (Exception e) when (e is ServerException || e is System.Data.Common.DbException || e is ObjectDisposedException)
            {
                return false;
            }
        }

        private async Task StoreAsync(CancellationToken token)
        {
            Run run = _Execution.Run;
            TenantScope scope = TenantScope.For(run.TenantId);
            HashSet<string> active;
            // Before the rows are read, so that a trial that ends meanwhile counts with the next turn.
            lock (_Lock) active = new HashSet<string>(_Active, StringComparer.Ordinal);
            List<RunCase> cases = await ReadAsync(f => _Database.RunCases.EnumerateAsync(scope, f, false, token), new RunCaseFilter { ParentId = run.Id }).ConfigureAwait(false);
            if (cases.TrueForAll(Standing.IsTask)) return;
            List<Trial> trials = await ReadAsync(f => _Database.Trials.EnumerateAsync(scope, f, false, token), new TrialFilter { ParentId = run.Id }).ConfigureAwait(false);
            List<Check> checks = await ReadAsync(f => _Database.Checks.EnumerateAsync(scope, f, false, token), new CheckFilter { ParentId = run.Id }).ConfigureAwait(false);
            Standing standing = Standing.Of(run, cases, trials, checks, active);
            WriteBatch batch = new WriteBatch().Save(standing.Changed).DeleteChildren<RunDimension>(run.Id).DeleteChildren<RunSubDimension>(run.Id).Add(standing.Rows.Dimensions).Add(standing.Rows.SubDimensions);
            // Not canceled half way, because then nobody knows whether it took its place in the order of the writes.
            token.ThrowIfCancellationRequested();
            await _Execution.WriteAsync(batch, Kinds, CancellationToken.None).ConfigureAwait(false);
        }

        private static async Task<List<T>> ReadAsync<T, TFilter>(Func<TFilter, Task<EnumerationResult<T>>> read, TFilter filter) where T : class where TFilter : EnumerationQuery
        {
            List<T> ret = new List<T>();
            filter.MaxResults = EnumerationQuery.MaxPageSize;
            do
            {
                EnumerationResult<T> page = await read(filter).ConfigureAwait(false);
                ret.AddRange(page.Objects);
                filter.ContinuationToken = page.ContinuationToken;
            }
            while (filter.ContinuationToken != null);
            return ret;
        }
    }
}
