namespace Waffle.Server.Core.Database.Postgresql.Queries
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
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                test_id TEXT COLLATE "C" NOT NULL,
                suite TEXT COLLATE "C" NOT NULL,
                base_version INTEGER NOT NULL,
                hash TEXT COLLATE "C" NOT NULL,
                size_chars BIGINT NOT NULL,
                template TEXT COLLATE "C" NOT NULL,
                changed_by_user_id TEXT COLLATE "C",
                changed_by_name TEXT COLLATE "C",
                updated_utc TIMESTAMPTZ NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,
            "CREATE UNIQUE INDEX IF NOT EXISTS ux_test_changes_tenant_id_test_id ON test_changes (tenant_id, test_id)",
            """
            CREATE TABLE IF NOT EXISTS test_change_sets (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                hash TEXT COLLATE "C" NOT NULL,
                name TEXT COLLATE "C" NOT NULL,
                files TEXT COLLATE "C" NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,
            "CREATE UNIQUE INDEX IF NOT EXISTS ux_test_change_sets_tenant_id_hash ON test_change_sets (tenant_id, hash)",
            """
            CREATE TABLE IF NOT EXISTS run_test_sets (
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                set_id TEXT COLLATE "C" NOT NULL REFERENCES test_change_sets (id),
                position INTEGER NOT NULL,
                PRIMARY KEY (run_id, position)
            )
            """,
            "CREATE INDEX IF NOT EXISTS ix_run_test_sets_set_id ON run_test_sets (set_id)",
            "ALTER TABLE runs ADD COLUMN factory_tests TEXT COLLATE \"C\" NOT NULL DEFAULT 'original'",
            "ALTER TABLE runs ADD COLUMN changes_hash TEXT COLLATE \"C\"",
            "ALTER TABLE runs ADD COLUMN changed_tests TEXT COLLATE \"C\" NOT NULL DEFAULT '[]'",
            "ALTER TABLE runs ADD COLUMN suite_phrases TEXT NOT NULL DEFAULT '{}'",
            "ALTER TABLE run_cases ADD COLUMN case_name TEXT COLLATE \"C\"",
            "ALTER TABLE trials ADD COLUMN case_name TEXT COLLATE \"C\"",
            // Runs from before read their own suites when they start, because nobody kept them.
            "ALTER TABLE runs ADD COLUMN tests_stored BOOLEAN NOT NULL DEFAULT FALSE"
        };
    }
}
