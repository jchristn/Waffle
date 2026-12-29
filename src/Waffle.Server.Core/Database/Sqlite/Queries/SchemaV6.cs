namespace Waffle.Server.Core.Database.Sqlite.Queries
{
    using System.Collections.Generic;

    /// <summary>
    /// Changes of tests that ship with Waffle, and the tests of each run as they were when it was created.
    /// </summary>
    internal static class SchemaV6
    {
        internal static readonly IReadOnlyList<string> Statements = new List<string>
        {
            """
            CREATE TABLE IF NOT EXISTS test_changes (
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                test_id TEXT NOT NULL,
                suite TEXT NOT NULL,
                base_version INTEGER NOT NULL,
                hash TEXT NOT NULL,
                size_chars INTEGER NOT NULL,
                template TEXT NOT NULL,
                changed_by_user_id TEXT,
                changed_by_name TEXT,
                updated_utc TEXT NOT NULL,
                created_utc TEXT NOT NULL
            )
            """,
            "CREATE UNIQUE INDEX IF NOT EXISTS ux_test_changes_tenant_id_test_id ON test_changes (tenant_id, test_id)",
            """
            CREATE TABLE IF NOT EXISTS test_change_sets (
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                hash TEXT NOT NULL,
                name TEXT NOT NULL,
                files TEXT NOT NULL,
                created_utc TEXT NOT NULL
            )
            """,
            "CREATE UNIQUE INDEX IF NOT EXISTS ux_test_change_sets_tenant_id_hash ON test_change_sets (tenant_id, hash)",
            """
            CREATE TABLE IF NOT EXISTS run_test_sets (
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                set_id TEXT NOT NULL REFERENCES test_change_sets (id),
                position INTEGER NOT NULL,
                PRIMARY KEY (run_id, position)
            )
            """,
            "CREATE INDEX IF NOT EXISTS ix_run_test_sets_set_id ON run_test_sets (set_id)",
            "ALTER TABLE runs ADD COLUMN factory_tests TEXT NOT NULL DEFAULT 'original'",
            "ALTER TABLE runs ADD COLUMN changes_hash TEXT",
            "ALTER TABLE runs ADD COLUMN changed_tests TEXT NOT NULL DEFAULT '[]'",
            "ALTER TABLE runs ADD COLUMN suite_phrases TEXT NOT NULL DEFAULT '{}'",
            "ALTER TABLE run_cases ADD COLUMN case_name TEXT",
            "ALTER TABLE trials ADD COLUMN case_name TEXT",
            // Runs from before read their own suites when they start, because nobody kept them.
            "ALTER TABLE runs ADD COLUMN tests_stored INTEGER NOT NULL DEFAULT 0"
        };
    }
}
