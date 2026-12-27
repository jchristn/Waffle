namespace Waffle.Server.Core.Database.Postgresql.Queries
{
    using System.Collections.Generic;

    /// <summary>
    /// Counts of checks without those that are for information only, as the dimensions always had them.
    /// </summary>
    internal static class SchemaV3
    {
        internal static readonly IReadOnlyList<string> Statements = new List<string>
        {
            "UPDATE trials SET checks_total = checks_total - (SELECT COUNT(*) FROM checks c WHERE c.trial_id = trials.id AND NOT c.required), checks_passed = checks_passed - (SELECT COUNT(*) FROM checks c WHERE c.trial_id = trials.id AND NOT c.required AND c.status = 'passed') WHERE EXISTS (SELECT 1 FROM checks c WHERE c.trial_id = trials.id AND NOT c.required)",
            "UPDATE runs SET checks_total = checks_total - (SELECT COUNT(*) FROM checks c WHERE c.run_id = runs.id AND NOT c.required), checks_passed = checks_passed - (SELECT COUNT(*) FROM checks c WHERE c.run_id = runs.id AND NOT c.required AND c.status = 'passed') WHERE state IN ('completed', 'incomplete', 'failed', 'cancelled') AND EXISTS (SELECT 1 FROM checks c WHERE c.run_id = runs.id AND NOT c.required)"
        };
    }
}
