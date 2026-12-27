namespace Waffle.Server.Core.Runs
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// What the telemetry sink remembers about a trial until it ends: places in lists and which record belongs to which. All of
    /// it is found by record id, so a batch that is written again gives the same rows.
    /// </summary>
    internal sealed class TelemetryTrial
    {
        private readonly Dictionary<string, int> _Counts = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _Places = new Dictionary<string, int>();

        /// <summary>
        /// Session record id of a turn record id.
        /// </summary>
        internal Dictionary<string, string?> SessionOfTurn { get; } = new Dictionary<string, string?>();

        /// <summary>
        /// Index of a turn by record id.
        /// </summary>
        internal Dictionary<string, int> TurnIndexes { get; } = new Dictionary<string, int>();

        /// <summary>
        /// Row id of the request that carried a vote, by the record id of the vote.
        /// </summary>
        internal Dictionary<string, string> RequestOfVote { get; } = new Dictionary<string, string>();

        /// <summary>
        /// Votes by the record id of their check and then by row id. The check says how far they agree, and it ends after them.
        /// </summary>
        internal Dictionary<string, Dictionary<string, JudgeVote>> Votes { get; } = new Dictionary<string, Dictionary<string, JudgeVote>>();

        /// <summary>
        /// Last attempt of a request by the record id of the request.
        /// </summary>
        internal Dictionary<string, RequestAttempt> LastAttempts { get; } = new Dictionary<string, RequestAttempt>();

        /// <summary>
        /// Whether the last attempt of a request was streamed, by the record id of the request.
        /// </summary>
        internal Dictionary<string, bool?> Streamed { get; } = new Dictionary<string, bool?>();

        /// <summary>
        /// Checks that are for information and do not count for the score, by record id. The value says whether the check passed.
        /// </summary>
        internal Dictionary<string, bool> Unscored { get; } = new Dictionary<string, bool>();

        /// <summary>
        /// Kind of the last error of the subject.
        /// </summary>
        internal string? ErrorClass { get; set; } = null;

        /// <summary>
        /// Whether rows of an earlier attempt at this trial were removed.
        /// </summary>
        internal bool Cleared { get; set; } = false;

        /// <summary>
        /// Place of a record in a list, from 0.
        /// </summary>
        /// <param name="list">List.</param>
        /// <param name="recordId">Record id.</param>
        /// <returns>The same place each time for the same record.</returns>
        internal int Place(string list, string recordId)
        {
            Require.NotBlank(list, nameof(list));
            Require.NotBlank(recordId, nameof(recordId));
            if (_Places.TryGetValue(recordId, out int place)) return place;
            place = _Counts.GetValueOrDefault(list);
            _Counts[list] = place + 1;
            _Places[recordId] = place;
            return place;
        }
    }
}
