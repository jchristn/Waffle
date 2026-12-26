namespace Waffle.Server.Core.Database.Postgresql.Queries
{
    using System.Collections.Generic;

    /// <summary>
    /// What the judge used in parts of a run that were given up.
    /// </summary>
    internal static class SchemaV2
    {
        internal static readonly IReadOnlyList<string> Statements = new List<string>
        {
            "ALTER TABLE runs ADD COLUMN earlier_judge_requests BIGINT NOT NULL DEFAULT 0",
            "ALTER TABLE runs ADD COLUMN earlier_judge_input_tokens BIGINT NOT NULL DEFAULT 0",
            "ALTER TABLE runs ADD COLUMN earlier_judge_output_tokens BIGINT NOT NULL DEFAULT 0",
            "ALTER TABLE runs ADD COLUMN earlier_cost_without_judge_usd NUMERIC(20,8)",
            // Version 1 did not store the part of the judge. Where a judge can have been at work, the cost without it stays unknown.
            "UPDATE runs SET earlier_cost_without_judge_usd = earlier_cost_usd WHERE judge_id IS NULL AND profile_id IS NULL AND judge_requests = 0"
        };
    }
}
