namespace Waffle.Server.Core.Database.Postgresql.Queries
{
    using System.Collections.Generic;

    /// <summary>
    /// What a leaderboard needs to say what was measured: versions of the suites, the build of the model and replies that were cut off.
    /// </summary>
    internal static class SchemaV5
    {
        internal static readonly IReadOnlyList<string> Statements = new List<string>
        {
            "ALTER TABLE runs ADD COLUMN suite_versions TEXT COLLATE \"C\" NOT NULL DEFAULT '{}'",
            "ALTER TABLE runs ADD COLUMN quantization TEXT COLLATE \"C\"",
            "ALTER TABLE runs ADD COLUMN parameter_size TEXT COLLATE \"C\"",
            "ALTER TABLE runs ADD COLUMN context_tokens INTEGER",
            "ALTER TABLE run_cases ADD COLUMN truncated_trials INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE run_cases ADD COLUMN prompt_too_long BOOLEAN NOT NULL DEFAULT FALSE",
            // Reports did not say it before. The requests of runs with telemetry do.
            "UPDATE run_cases SET truncated_trials = (SELECT COUNT(DISTINCT q.trial_id) FROM model_requests q JOIN trials t ON t.id = q.trial_id WHERE t.case_id = run_cases.id AND q.purpose = 'subject' AND LOWER(q.finish_reason) IN ('length', 'max_tokens', 'model_context_window_exceeded'))"
        };
    }
}
