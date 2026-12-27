namespace Waffle.Server.Core.Database.Postgresql.Queries
{
    using System.Collections.Generic;

    /// <summary>
    /// How far the cases of a run are, by dimension, sub-dimension and case.
    /// </summary>
    internal static class SchemaV4
    {
        internal static readonly IReadOnlyList<string> Statements = new List<string>
        {
            "ALTER TABLE run_dimensions ADD COLUMN planned_cases INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE run_dimensions ADD COLUMN completed_cases INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE run_subdimensions ADD COLUMN planned_cases INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE run_subdimensions ADD COLUMN completed_cases INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE run_cases ADD COLUMN completed_trials INTEGER NOT NULL DEFAULT 0",
            "UPDATE run_dimensions SET planned_cases = (SELECT COUNT(*) FROM run_cases c WHERE c.run_id = run_dimensions.run_id AND c.dimension = run_dimensions.dimension AND c.status <> 'notApplicable'), completed_cases = (SELECT COUNT(*) FROM run_cases c WHERE c.run_id = run_dimensions.run_id AND c.dimension = run_dimensions.dimension AND c.status IN ('graded', 'error'))",
            "UPDATE run_subdimensions SET planned_cases = (SELECT COUNT(*) FROM run_cases c WHERE c.run_id = run_subdimensions.run_id AND c.dimension = run_subdimensions.dimension AND c.sub_dimension = run_subdimensions.sub_dimension AND c.status <> 'notApplicable'), completed_cases = (SELECT COUNT(*) FROM run_cases c WHERE c.run_id = run_subdimensions.run_id AND c.dimension = run_subdimensions.dimension AND c.sub_dimension = run_subdimensions.sub_dimension AND c.status IN ('graded', 'error'))",
            "UPDATE run_cases SET completed_trials = (SELECT COUNT(*) FROM trials t WHERE t.case_id = run_cases.id AND t.status IN ('graded', 'error'))"
        };
    }
}
