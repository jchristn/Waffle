namespace Waffle.Server.Core.Results
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Rows that telemetry or an earlier attempt stored for a run, so that the report completes them instead of repeating them.
    /// </summary>
    internal sealed class StoredTrace
    {
        private readonly Dictionary<string, List<TrialSession>> _Sessions = new Dictionary<string, List<TrialSession>>();
        private readonly Dictionary<string, List<FileChange>> _Files = new Dictionary<string, List<FileChange>>();
        private readonly HashSet<string> _Voted = new HashSet<string>();
        private readonly Dictionary<string, Queue<Check>> _Checks = new Dictionary<string, Queue<Check>>();

        /// <summary>
        /// Read the rows of a run.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="run">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Rows.</returns>
        internal static async Task<StoredTrace> ReadAsync(IDatabase database, Run run, CancellationToken token)
        {
            Require.NotNull(database, nameof(database));
            Require.NotNull(run, nameof(run));
            StoredTrace ret = new StoredTrace();
            TenantScope scope = TenantScope.For(run.TenantId);
            TrialSessionFilter sessions = new TrialSessionFilter { ParentId = run.Id, MaxResults = EnumerationQuery.MaxPageSize };
            do
            {
                EnumerationResult<TrialSession> page = await database.TrialSessions.EnumerateAsync(scope, sessions, true, token).ConfigureAwait(false);
                foreach (TrialSession item in page.Objects) Add(ret._Sessions, item.TrialId, item);
                sessions.ContinuationToken = page.ContinuationToken;
            }
            while (sessions.ContinuationToken != null);
            FileChangeFilter files = new FileChangeFilter { ParentId = run.Id, MaxResults = EnumerationQuery.MaxPageSize };
            do
            {
                EnumerationResult<FileChange> page = await database.FileChanges.EnumerateAsync(scope, files, true, token).ConfigureAwait(false);
                foreach (FileChange item in page.Objects) Add(ret._Files, item.TrialId, item);
                files.ContinuationToken = page.ContinuationToken;
            }
            while (files.ContinuationToken != null);
            JudgeVoteFilter votes = new JudgeVoteFilter { ParentId = run.Id, MaxResults = EnumerationQuery.MaxPageSize };
            do
            {
                EnumerationResult<JudgeVote> page = await database.JudgeVotes.EnumerateAsync(scope, votes, true, token).ConfigureAwait(false);
                foreach (JudgeVote item in page.Objects) ret._Voted.Add(item.TrialId);
                votes.ContinuationToken = page.ContinuationToken;
            }
            while (votes.ContinuationToken != null);
            List<Check> checks = new List<Check>();
            CheckFilter filter = new CheckFilter { ParentId = run.Id, MaxResults = EnumerationQuery.MaxPageSize };
            do
            {
                EnumerationResult<Check> page = await database.Checks.EnumerateAsync(scope, filter, true, token).ConfigureAwait(false);
                checks.AddRange(page.Objects);
                filter.ContinuationToken = page.ContinuationToken;
            }
            while (filter.ContinuationToken != null);
            foreach (Check item in checks.OrderBy(c => c.Position))
            {
                string key = Key(item.TrialId, item.CheckKey);
                if (!ret._Checks.TryGetValue(key, out Queue<Check>? queue)) ret._Checks[key] = queue = new Queue<Check>();
                queue.Enqueue(item);
            }
            return ret;
        }

        /// <summary>
        /// Sessions of a trial.
        /// </summary>
        /// <param name="trialId">Trial.</param>
        /// <returns>Sessions, possibly none.</returns>
        internal IReadOnlyList<TrialSession> SessionsOf(string trialId)
        {
            return _Sessions.GetValueOrDefault(Require.NotBlank(trialId, nameof(trialId))) ?? new List<TrialSession>();
        }

        /// <summary>
        /// Changed files of a trial.
        /// </summary>
        /// <param name="trialId">Trial.</param>
        /// <returns>Files, possibly none.</returns>
        internal IReadOnlyList<FileChange> FilesOf(string trialId)
        {
            return _Files.GetValueOrDefault(Require.NotBlank(trialId, nameof(trialId))) ?? new List<FileChange>();
        }

        /// <summary>
        /// Whether votes of a trial are stored, with their prompts and replies.
        /// </summary>
        /// <param name="trialId">Trial.</param>
        /// <returns>True when there are.</returns>
        internal bool HasVotes(string trialId)
        {
            return _Voted.Contains(Require.NotBlank(trialId, nameof(trialId)));
        }

        /// <summary>
        /// The next stored check with a key. Checks of the same name are given in their order.
        /// </summary>
        /// <param name="trialId">Trial.</param>
        /// <param name="checkKey">Check id inside the case.</param>
        /// <returns>Check, or null when there is none left.</returns>
        internal Check? TakeCheck(string trialId, string? checkKey)
        {
            return _Checks.TryGetValue(Key(Require.NotBlank(trialId, nameof(trialId)), checkKey ?? ""), out Queue<Check>? queue) && queue.Count > 0 ? queue.Dequeue() : null;
        }

        /// <summary>
        /// The stored checks of a trial that were not taken yet, in their order.
        /// </summary>
        /// <param name="trialId">Trial.</param>
        /// <returns>Checks, possibly none.</returns>
        internal IReadOnlyList<Check> ChecksOf(string trialId)
        {
            string start = Key(Require.NotBlank(trialId, nameof(trialId)), "");
            return _Checks.Where(c => c.Key.StartsWith(start, StringComparison.Ordinal)).SelectMany(c => c.Value).OrderBy(c => c.Position).ToList();
        }

        private static string Key(string trialId, string checkKey)
        {
            return trialId + "|" + checkKey;
        }

        private static void Add<T>(Dictionary<string, List<T>> lists, string trialId, T item)
        {
            if (!lists.TryGetValue(trialId, out List<T>? list)) lists[trialId] = list = new List<T>();
            list.Add(item);
        }
    }
}
