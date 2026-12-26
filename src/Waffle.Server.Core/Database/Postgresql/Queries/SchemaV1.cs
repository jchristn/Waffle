namespace Waffle.Server.Core.Database.Postgresql.Queries
{
    using System.Collections.Generic;

    internal static class SchemaV1
    {
        internal static readonly IReadOnlyList<string> Statements = new List<string>
        {
            """
            CREATE TABLE IF NOT EXISTS tenants (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                name TEXT COLLATE "C" NOT NULL,
                active BOOLEAN NOT NULL,
                protected BOOLEAN NOT NULL,
                allow_viewer_content BOOLEAN NOT NULL,
                updated_utc TIMESTAMPTZ NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_tenants_name ON tenants (LOWER(name))
            """,

            """
            CREATE TABLE IF NOT EXISTS users (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                email TEXT COLLATE "C" NOT NULL,
                first_name TEXT COLLATE "C",
                last_name TEXT COLLATE "C",
                role TEXT COLLATE "C" NOT NULL,
                active BOOLEAN NOT NULL,
                protected BOOLEAN NOT NULL,
                password_hash TEXT COLLATE "C" NOT NULL,
                last_login_utc TIMESTAMPTZ,
                updated_utc TIMESTAMPTZ NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_users_tenant_id_email ON users (tenant_id, email)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_users_tenant_id_created_utc_id ON users (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_users_email ON users (email)
            """,

            """
            CREATE TABLE IF NOT EXISTS credentials (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                user_id TEXT COLLATE "C" NOT NULL REFERENCES users (id) ON DELETE CASCADE,
                name TEXT COLLATE "C" NOT NULL,
                access_key TEXT COLLATE "C" NOT NULL,
                secret_hash TEXT COLLATE "C" NOT NULL,
                secret_last4 TEXT COLLATE "C" NOT NULL,
                role TEXT COLLATE "C" NOT NULL,
                active BOOLEAN NOT NULL,
                expires_utc TIMESTAMPTZ,
                last_used_utc TIMESTAMPTZ,
                updated_utc TIMESTAMPTZ NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_credentials_access_key ON credentials (access_key)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_credentials_tenant_id_created_utc_id ON credentials (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_credentials_user_id ON credentials (user_id)
            """,

            """
            CREATE TABLE IF NOT EXISTS sessions (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                user_id TEXT COLLATE "C" NOT NULL REFERENCES users (id) ON DELETE CASCADE,
                token_hash TEXT COLLATE "C" NOT NULL,
                source_ip TEXT COLLATE "C",
                user_agent TEXT COLLATE "C",
                expires_utc TIMESTAMPTZ NOT NULL,
                last_used_utc TIMESTAMPTZ,
                revoked_utc TIMESTAMPTZ,
                revocation_reason TEXT COLLATE "C",
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_sessions_token_hash ON sessions (token_hash)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_sessions_tenant_id_created_utc_id ON sessions (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_sessions_user_id ON sessions (user_id)
            """,

            """
            CREATE TABLE IF NOT EXISTS audit_events (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C",
                event_type TEXT COLLATE "C" NOT NULL,
                outcome TEXT COLLATE "C" NOT NULL,
                user_id TEXT COLLATE "C",
                credential_id TEXT COLLATE "C",
                principal TEXT COLLATE "C",
                method TEXT COLLATE "C",
                path TEXT COLLATE "C",
                resource_type TEXT COLLATE "C",
                resource_id TEXT COLLATE "C",
                resource_name TEXT COLLATE "C",
                reason TEXT COLLATE "C",
                status_code INTEGER,
                source_ip TEXT COLLATE "C",
                request_id TEXT COLLATE "C",
                trace_id TEXT COLLATE "C",
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_audit_events_tenant_id_created_utc_id ON audit_events (tenant_id, created_utc, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS secrets (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT COLLATE "C" NOT NULL,
                description TEXT COLLATE "C",
                last4 TEXT COLLATE "C",
                value_encrypted TEXT COLLATE "C" NOT NULL,
                key_id TEXT COLLATE "C",
                updated_utc TIMESTAMPTZ NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_secrets_tenant_id_name ON secrets (tenant_id, LOWER(name))
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_secrets_tenant_id_created_utc_id ON secrets (tenant_id, created_utc, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS subjects (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT COLLATE "C" NOT NULL,
                description TEXT COLLATE "C",
                access TEXT COLLATE "C" NOT NULL,
                provider TEXT COLLATE "C",
                endpoint TEXT COLLATE "C",
                model TEXT COLLATE "C",
                auth TEXT COLLATE "C" NOT NULL,
                auth_header TEXT COLLATE "C",
                secret_id TEXT COLLATE "C",
                key_reference TEXT COLLATE "C",
                headers TEXT COLLATE "C" NOT NULL,
                header_secrets TEXT COLLATE "C" NOT NULL,
                timeout_seconds INTEGER NOT NULL,
                enable_tools BOOLEAN NOT NULL,
                harness TEXT COLLATE "C",
                command TEXT COLLATE "C",
                runner_only BOOLEAN NOT NULL,
                input_price_per_million_tokens NUMERIC(20,8),
                output_price_per_million_tokens NUMERIC(20,8),
                labels TEXT COLLATE "C" NOT NULL,
                active BOOLEAN NOT NULL,
                last_test_utc TIMESTAMPTZ,
                last_test_succeeded BOOLEAN,
                last_test_message TEXT COLLATE "C",
                updated_utc TIMESTAMPTZ NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_subjects_tenant_id_name ON subjects (tenant_id, LOWER(name))
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_subjects_tenant_id_created_utc_id ON subjects (tenant_id, created_utc, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS judges (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT COLLATE "C" NOT NULL,
                description TEXT COLLATE "C",
                subject_id TEXT COLLATE "C" NOT NULL REFERENCES subjects (id) ON DELETE CASCADE,
                family TEXT COLLATE "C",
                kappa DOUBLE PRECISION,
                max_tokens INTEGER NOT NULL,
                max_retries INTEGER NOT NULL,
                active BOOLEAN NOT NULL,
                updated_utc TIMESTAMPTZ NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_judges_tenant_id_name ON judges (tenant_id, LOWER(name))
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_judges_tenant_id_created_utc_id ON judges (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_judges_subject_id ON judges (subject_id)
            """,

            """
            CREATE TABLE IF NOT EXISTS profiles (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" REFERENCES tenants (id) ON DELETE CASCADE,
                built_in BOOLEAN NOT NULL,
                name TEXT COLLATE "C" NOT NULL,
                description TEXT COLLATE "C",
                hash TEXT COLLATE "C" NOT NULL,
                document TEXT COLLATE "C",
                updated_utc TIMESTAMPTZ NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_profiles_tenant_id_name ON profiles (tenant_id, LOWER(name))
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_profiles_tenant_id_created_utc_id ON profiles (tenant_id, created_utc, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS suites (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" REFERENCES tenants (id) ON DELETE CASCADE,
                built_in BOOLEAN NOT NULL,
                name TEXT COLLATE "C" NOT NULL,
                description TEXT COLLATE "C",
                hash TEXT COLLATE "C" NOT NULL,
                file_count INTEGER NOT NULL,
                size_bytes BIGINT NOT NULL,
                suite_count INTEGER NOT NULL,
                template_count INTEGER NOT NULL,
                dimensions TEXT COLLATE "C" NOT NULL,
                valid BOOLEAN NOT NULL,
                errors TEXT COLLATE "C" NOT NULL,
                updated_utc TIMESTAMPTZ NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_suites_tenant_id_name ON suites (tenant_id, LOWER(name))
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_suites_tenant_id_created_utc_id ON suites (tenant_id, created_utc, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS suite_files (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" REFERENCES tenants (id) ON DELETE CASCADE,
                suite_id TEXT COLLATE "C" NOT NULL REFERENCES suites (id) ON DELETE CASCADE,
                path TEXT COLLATE "C" NOT NULL,
                hash TEXT COLLATE "C" NOT NULL,
                size_bytes BIGINT NOT NULL,
                content TEXT COLLATE "C",
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_suite_files_suite_id_path ON suite_files (suite_id, path)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_suite_files_tenant_id_created_utc_id ON suite_files (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_suite_files_suite_id_path_id ON suite_files (suite_id, path, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS packs (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT COLLATE "C" NOT NULL,
                description TEXT COLLATE "C",
                version TEXT COLLATE "C",
                language TEXT COLLATE "C",
                hash TEXT COLLATE "C" NOT NULL,
                file_count INTEGER NOT NULL,
                size_bytes BIGINT NOT NULL,
                task_count INTEGER NOT NULL,
                valid BOOLEAN NOT NULL,
                errors TEXT COLLATE "C" NOT NULL,
                updated_utc TIMESTAMPTZ NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_packs_tenant_id_name ON packs (tenant_id, LOWER(name))
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_packs_tenant_id_created_utc_id ON packs (tenant_id, created_utc, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS pack_files (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                pack_id TEXT COLLATE "C" NOT NULL REFERENCES packs (id) ON DELETE CASCADE,
                path TEXT COLLATE "C" NOT NULL,
                hash TEXT COLLATE "C" NOT NULL,
                size_bytes BIGINT NOT NULL,
                payload_id TEXT COLLATE "C",
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_pack_files_pack_id_path ON pack_files (pack_id, path)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_pack_files_tenant_id_created_utc_id ON pack_files (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_pack_files_pack_id_path_id ON pack_files (pack_id, path, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS runners (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT COLLATE "C" NOT NULL,
                labels TEXT COLLATE "C" NOT NULL,
                state TEXT COLLATE "C" NOT NULL,
                version TEXT COLLATE "C",
                platform TEXT COLLATE "C",
                capabilities TEXT COLLATE "C" NOT NULL,
                max_runs INTEGER NOT NULL,
                active_runs INTEGER NOT NULL,
                credential_hash TEXT COLLATE "C" NOT NULL,
                connected_utc TIMESTAMPTZ,
                last_seen_utc TIMESTAMPTZ,
                revoked_utc TIMESTAMPTZ,
                updated_utc TIMESTAMPTZ NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_runners_tenant_id_name ON runners (tenant_id, LOWER(name))
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_runners_tenant_id_created_utc_id ON runners (tenant_id, created_utc, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS runner_events (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                runner_id TEXT COLLATE "C" NOT NULL REFERENCES runners (id) ON DELETE CASCADE,
                event_type TEXT COLLATE "C" NOT NULL,
                message TEXT COLLATE "C",
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_runner_events_tenant_id_created_utc_id ON runner_events (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_runner_events_runner_id_created_utc_id ON runner_events (runner_id, created_utc, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS runner_enrollments (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT COLLATE "C" NOT NULL,
                labels TEXT COLLATE "C" NOT NULL,
                token_hash TEXT COLLATE "C" NOT NULL,
                expires_utc TIMESTAMPTZ NOT NULL,
                used_utc TIMESTAMPTZ,
                runner_id TEXT COLLATE "C",
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_runner_enrollments_token_hash ON runner_enrollments (token_hash)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_runner_enrollments_tenant_id_created_utc_id ON runner_enrollments (tenant_id, created_utc, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS runs (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT COLLATE "C" NOT NULL,
                state TEXT COLLATE "C" NOT NULL,
                source TEXT COLLATE "C" NOT NULL,
                executor TEXT COLLATE "C" NOT NULL,
                executor_name TEXT COLLATE "C",
                runner_id TEXT COLLATE "C",
                subject_id TEXT COLLATE "C",
                judge_id TEXT COLLATE "C",
                profile_id TEXT COLLATE "C",
                parent_run_id TEXT COLLATE "C",
                created_by_user_id TEXT COLLATE "C",
                idempotency_key TEXT COLLATE "C",
                request_hash TEXT COLLATE "C",
                request_document TEXT COLLATE "C",
                selection TEXT COLLATE "C" NOT NULL,
                steps TEXT COLLATE "C" NOT NULL,
                record_names TEXT COLLATE "C" NOT NULL,
                subject_name TEXT COLLATE "C",
                subject_access TEXT COLLATE "C",
                provider TEXT COLLATE "C",
                model TEXT COLLATE "C",
                served_model TEXT COLLATE "C",
                endpoint_host TEXT COLLATE "C",
                harness TEXT COLLATE "C",
                judge_model TEXT COLLATE "C",
                configuration_hash TEXT COLLATE "C",
                waffle_version TEXT COLLATE "C",
                report_run_id TEXT COLLATE "C",
                report_hash TEXT COLLATE "C",
                report_payload_id TEXT COLLATE "C",
                seed INTEGER,
                trials INTEGER NOT NULL,
                overall_score DOUBLE PRECISION,
                overall_low DOUBLE PRECISION,
                overall_high DOUBLE PRECISION,
                dimension_count INTEGER NOT NULL,
                case_count INTEGER NOT NULL,
                trial_count INTEGER NOT NULL,
                completed_trials INTEGER NOT NULL,
                error_count INTEGER NOT NULL,
                pack_trials INTEGER NOT NULL,
                completed_pack_trials INTEGER NOT NULL,
                passed_pack_trials INTEGER NOT NULL,
                not_applicable_count INTEGER NOT NULL,
                checks_total BIGINT NOT NULL,
                checks_passed BIGINT NOT NULL,
                input_tokens BIGINT NOT NULL,
                output_tokens BIGINT NOT NULL,
                requests BIGINT NOT NULL,
                retries BIGINT NOT NULL,
                judge_requests BIGINT NOT NULL,
                tokens_estimated BOOLEAN NOT NULL,
                estimated_cost_usd NUMERIC(20,8),
                measurement_requests BIGINT NOT NULL,
                measurement_input_tokens BIGINT NOT NULL,
                measurement_output_tokens BIGINT NOT NULL,
                measurement_cost_usd NUMERIC(20,8),
                judge_input_tokens BIGINT,
                judge_output_tokens BIGINT,
                judge_cost_usd NUMERIC(20,8),
                pack_requests BIGINT NOT NULL,
                pack_input_tokens BIGINT NOT NULL,
                pack_output_tokens BIGINT NOT NULL,
                pack_cost_usd NUMERIC(20,8),
                earlier_requests BIGINT NOT NULL,
                earlier_input_tokens BIGINT NOT NULL,
                earlier_output_tokens BIGINT NOT NULL,
                earlier_cost_usd NUMERIC(20,8),
                earlier_judge_requests BIGINT NOT NULL,
                earlier_judge_input_tokens BIGINT NOT NULL,
                earlier_judge_output_tokens BIGINT NOT NULL,
                earlier_cost_without_judge_usd NUMERIC(20,8),
                total_tokens BIGINT NOT NULL,
                total_cost_usd NUMERIC(20,8),
                max_tokens BIGINT,
                max_cost_usd NUMERIC(20,8),
                max_requests BIGINT,
                telemetry_level TEXT COLLATE "C",
                capture_content BOOLEAN NOT NULL,
                telemetry_complete BOOLEAN NOT NULL,
                dropped_records BIGINT NOT NULL,
                complete BOOLEAN NOT NULL,
                incomplete_reason TEXT COLLATE "C",
                error_code TEXT COLLATE "C",
                error_message TEXT COLLATE "C",
                warnings TEXT COLLATE "C" NOT NULL,
                strengths TEXT COLLATE "C" NOT NULL,
                weaknesses TEXT COLLATE "C" NOT NULL,
                messages TEXT COLLATE "C" NOT NULL,
                suite_hashes TEXT COLLATE "C" NOT NULL,
                labels TEXT COLLATE "C" NOT NULL,
                machine TEXT COLLATE "C",
                operating_system TEXT COLLATE "C",
                processor TEXT COLLATE "C",
                runtime TEXT COLLATE "C",
                command_line TEXT COLLATE "C",
                epoch INTEGER NOT NULL,
                last_sequence BIGINT NOT NULL,
                pinned BOOLEAN NOT NULL,
                content_expired_utc TIMESTAMPTZ,
                replay_blocked_by TEXT,
                queued_utc TIMESTAMPTZ,
                started_utc TIMESTAMPTZ,
                completed_utc TIMESTAMPTZ,
                duration_ms BIGINT,
                updated_utc TIMESTAMPTZ NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_runs_tenant_id_idempotency_key ON runs (tenant_id, idempotency_key)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_runs_tenant_id_created_utc_id ON runs (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_runs_tenant_id_state ON runs (tenant_id, state)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_runs_tenant_id_subject_id ON runs (tenant_id, subject_id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_runs_tenant_id_started_utc ON runs (tenant_id, started_utc)
            """,

            """
            CREATE TABLE IF NOT EXISTS run_settings (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                step TEXT COLLATE "C" NOT NULL,
                scope TEXT COLLATE "C",
                name TEXT COLLATE "C" NOT NULL,
                value TEXT COLLATE "C",
                origin TEXT COLLATE "C" NOT NULL,
                origin_name TEXT COLLATE "C",
                group_name TEXT COLLATE "C" NOT NULL,
                unit TEXT COLLATE "C",
                affects_results BOOLEAN,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_settings_tenant_id_created_utc_id ON run_settings (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_settings_run_id_position_id ON run_settings (run_id, position, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS run_phases (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                name TEXT COLLATE "C" NOT NULL,
                status TEXT COLLATE "C" NOT NULL,
                started_utc TIMESTAMPTZ,
                start_offset_ms DOUBLE PRECISION,
                duration_ms DOUBLE PRECISION,
                queued_ms DOUBLE PRECISION,
                active_ms DOUBLE PRECISION,
                item_count INTEGER NOT NULL,
                completed_count INTEGER NOT NULL,
                limit_reached TEXT COLLATE "C",
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_phases_tenant_id_created_utc_id ON run_phases (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_phases_run_id_position_id ON run_phases (run_id, position, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS run_events (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                sequence BIGINT NOT NULL,
                kind TEXT COLLATE "C" NOT NULL,
                severity TEXT COLLATE "C" NOT NULL,
                code TEXT COLLATE "C",
                message TEXT COLLATE "C",
                parameters TEXT COLLATE "C" NOT NULL,
                case_id TEXT COLLATE "C",
                trial_id TEXT COLLATE "C",
                offset_ms DOUBLE PRECISION,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_events_tenant_id_created_utc_id ON run_events (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_events_run_id_sequence_id ON run_events (run_id, sequence, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS run_journal (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                epoch INTEGER NOT NULL,
                kind TEXT COLLATE "C" NOT NULL,
                entry_key TEXT COLLATE "C" NOT NULL,
                document TEXT COLLATE "C" NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_run_journal_run_id_kind_entry_key ON run_journal (run_id, kind, entry_key)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_journal_tenant_id_created_utc_id ON run_journal (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_journal_run_id_created_utc_id ON run_journal (run_id, created_utc, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS run_labels (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                name TEXT COLLATE "C" NOT NULL,
                value TEXT COLLATE "C" NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_labels_tenant_id_created_utc_id ON run_labels (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_labels_run_id_created_utc_id ON run_labels (run_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_labels_tenant_id_name_value ON run_labels (tenant_id, name, value)
            """,

            """
            CREATE TABLE IF NOT EXISTS run_dimensions (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                dimension TEXT COLLATE "C" NOT NULL,
                name TEXT COLLATE "C" NOT NULL,
                score DOUBLE PRECISION,
                low DOUBLE PRECISION,
                high DOUBLE PRECISION,
                cases INTEGER NOT NULL,
                trials INTEGER NOT NULL,
                checks_total BIGINT NOT NULL,
                checks_passed BIGINT NOT NULL,
                checks_deterministic BIGINT NOT NULL,
                checks_judged BIGINT NOT NULL,
                checks_not_graded BIGINT NOT NULL,
                errors INTEGER NOT NULL,
                not_applicable INTEGER NOT NULL,
                confidence TEXT COLLATE "C" NOT NULL,
                confidence_reasons TEXT COLLATE "C" NOT NULL,
                trial_agreement DOUBLE PRECISION,
                paraphrase_spread DOUBLE PRECISION,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_dimensions_tenant_id_created_utc_id ON run_dimensions (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_dimensions_run_id_position_id ON run_dimensions (run_id, position, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS run_subdimensions (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                dimension TEXT COLLATE "C" NOT NULL,
                sub_dimension TEXT COLLATE "C" NOT NULL,
                score DOUBLE PRECISION,
                low DOUBLE PRECISION,
                high DOUBLE PRECISION,
                cases INTEGER NOT NULL,
                trials INTEGER NOT NULL,
                indicative BOOLEAN NOT NULL,
                trap_score DOUBLE PRECISION,
                control_score DOUBLE PRECISION,
                confidence TEXT COLLATE "C" NOT NULL,
                confidence_reasons TEXT COLLATE "C" NOT NULL,
                metrics TEXT COLLATE "C" NOT NULL,
                curve TEXT COLLATE "C",
                grid TEXT COLLATE "C",
                calibration TEXT COLLATE "C",
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_subdimensions_tenant_id_created_utc_id ON run_subdimensions (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_subdimensions_run_id_position_id ON run_subdimensions (run_id, position, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS run_cases (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                case_key TEXT COLLATE "C" NOT NULL,
                template TEXT COLLATE "C" NOT NULL,
                dimension TEXT COLLATE "C" NOT NULL,
                sub_dimension TEXT COLLATE "C" NOT NULL,
                kind TEXT COLLATE "C" NOT NULL,
                variant INTEGER NOT NULL,
                paraphrase_index INTEGER NOT NULL,
                parameters TEXT COLLATE "C" NOT NULL,
                status TEXT COLLATE "C" NOT NULL,
                reason TEXT COLLATE "C",
                score DOUBLE PRECISION,
                pass_all BOOLEAN NOT NULL,
                pass_any BOOLEAN NOT NULL,
                trial_count INTEGER NOT NULL,
                error_count INTEGER NOT NULL,
                duration_ms BIGINT NOT NULL,
                input_tokens BIGINT NOT NULL,
                output_tokens BIGINT NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_cases_tenant_id_created_utc_id ON run_cases (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_cases_run_id_position_id ON run_cases (run_id, position, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_cases_run_id_dimension ON run_cases (run_id, dimension)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_run_cases_run_id_case_key ON run_cases (run_id, case_key)
            """,

            """
            CREATE TABLE IF NOT EXISTS trials (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                case_id TEXT COLLATE "C" NOT NULL,
                case_key TEXT COLLATE "C" NOT NULL,
                template TEXT COLLATE "C" NOT NULL,
                dimension TEXT COLLATE "C" NOT NULL,
                sub_dimension TEXT COLLATE "C" NOT NULL,
                trial_number INTEGER NOT NULL,
                status TEXT COLLATE "C" NOT NULL,
                score DOUBLE PRECISION NOT NULL,
                started_utc TIMESTAMPTZ,
                start_offset_ms DOUBLE PRECISION,
                duration_ms BIGINT NOT NULL,
                queue_ms DOUBLE PRECISION,
                model_ms DOUBLE PRECISION,
                tool_ms DOUBLE PRECISION,
                grading_ms DOUBLE PRECISION,
                setup_ms DOUBLE PRECISION,
                request_wait_ms DOUBLE PRECISION,
                retry_wait_ms DOUBLE PRECISION,
                first_output_wait_ms DOUBLE PRECISION,
                generating_ms DOUBLE PRECISION,
                response_ms DOUBLE PRECISION,
                cleanup_ms DOUBLE PRECISION,
                other_ms DOUBLE PRECISION,
                total_ms DOUBLE PRECISION,
                missing TEXT COLLATE "C" NOT NULL,
                input_tokens BIGINT NOT NULL,
                output_tokens BIGINT NOT NULL,
                cached_input_tokens BIGINT,
                cache_write_tokens BIGINT,
                reasoning_tokens BIGINT,
                requests INTEGER NOT NULL,
                retries INTEGER NOT NULL,
                error TEXT COLLATE "C",
                error_class TEXT COLLATE "C",
                stop_reason TEXT COLLATE "C",
                checks_total INTEGER NOT NULL,
                checks_passed INTEGER NOT NULL,
                has_transcript BOOLEAN NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_trials_tenant_id_created_utc_id ON trials (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_trials_run_id_position_id ON trials (run_id, position, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_trials_case_id ON trials (case_id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_trials_run_id_status ON trials (run_id, status)
            """,

            """
            CREATE TABLE IF NOT EXISTS checks (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                trial_id TEXT COLLATE "C" NOT NULL,
                case_id TEXT COLLATE "C" NOT NULL,
                template TEXT COLLATE "C" NOT NULL,
                dimension TEXT COLLATE "C" NOT NULL,
                sub_dimension TEXT COLLATE "C" NOT NULL,
                check_key TEXT COLLATE "C" NOT NULL,
                status TEXT COLLATE "C" NOT NULL,
                grader TEXT COLLATE "C" NOT NULL,
                judged BOOLEAN NOT NULL,
                required BOOLEAN NOT NULL,
                group_name TEXT COLLATE "C",
                confidence DOUBLE PRECISION,
                answered BOOLEAN,
                evidence TEXT COLLATE "C",
                expected TEXT COLLATE "C",
                observed TEXT COLLATE "C",
                duration_ms DOUBLE PRECISION,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_checks_tenant_id_created_utc_id ON checks (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_checks_run_id_position_id ON checks (run_id, position, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_checks_trial_id ON checks (trial_id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_checks_run_id_status ON checks (run_id, status)
            """,

            """
            CREATE TABLE IF NOT EXISTS judge_votes (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                trial_id TEXT COLLATE "C" NOT NULL,
                check_id TEXT COLLATE "C",
                vote_number INTEGER NOT NULL,
                judge_model TEXT COLLATE "C",
                passed BOOLEAN,
                confidence DOUBLE PRECISION,
                evidence TEXT COLLATE "C",
                request_id TEXT COLLATE "C",
                prompt_payload_id TEXT COLLATE "C",
                reply_payload_id TEXT COLLATE "C",
                attempts INTEGER NOT NULL,
                parse_failures INTEGER NOT NULL,
                agreement DOUBLE PRECISION,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_judge_votes_tenant_id_created_utc_id ON judge_votes (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_judge_votes_run_id_created_utc_id ON judge_votes (run_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_judge_votes_trial_id ON judge_votes (trial_id)
            """,

            """
            CREATE TABLE IF NOT EXISTS task_results (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                pack_id TEXT COLLATE "C",
                pack_name TEXT COLLATE "C" NOT NULL,
                pack_hash TEXT COLLATE "C",
                task TEXT COLLATE "C" NOT NULL,
                trial_number INTEGER NOT NULL,
                outcome TEXT COLLATE "C" NOT NULL,
                score DOUBLE PRECISION,
                reason TEXT COLLATE "C",
                duration_ms DOUBLE PRECISION,
                trial_id TEXT COLLATE "C",
                mutants TEXT COLLATE "C" NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_task_results_tenant_id_created_utc_id ON task_results (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_task_results_run_id_created_utc_id ON task_results (run_id, created_utc, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS performance_samples (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                probe TEXT COLLATE "C" NOT NULL,
                workload TEXT COLLATE "C",
                warmup BOOLEAN NOT NULL,
                concurrency INTEGER NOT NULL,
                exclusive BOOLEAN,
                target_input_tokens INTEGER,
                input_tokens BIGINT,
                output_tokens BIGINT,
                tokens_source TEXT COLLATE "C",
                headers_ms DOUBLE PRECISION,
                first_byte_ms DOUBLE PRECISION,
                first_output_ms DOUBLE PRECISION,
                last_output_ms DOUBLE PRECISION,
                total_ms DOUBLE PRECISION,
                output_tokens_per_second DOUBLE PRECISION,
                end_to_end_tokens_per_second DOUBLE PRECISION,
                status TEXT COLLATE "C" NOT NULL,
                error TEXT COLLATE "C",
                missing TEXT COLLATE "C" NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_performance_samples_tenant_id_created_utc_id ON performance_samples (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_performance_samples_run_id_position_id ON performance_samples (run_id, position, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS performance_summaries (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                probe TEXT COLLATE "C" NOT NULL,
                workload TEXT COLLATE "C",
                metric TEXT COLLATE "C" NOT NULL,
                unit TEXT COLLATE "C",
                concurrency INTEGER NOT NULL,
                sample_count INTEGER NOT NULL,
                failure_count INTEGER NOT NULL,
                minimum DOUBLE PRECISION,
                median DOUBLE PRECISION,
                mean DOUBLE PRECISION,
                maximum DOUBLE PRECISION,
                standard_deviation DOUBLE PRECISION,
                p95 DOUBLE PRECISION,
                p99 DOUBLE PRECISION,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_performance_summaries_tenant_id_created_utc_id ON performance_summaries (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_performance_summaries_run_id_position_id ON performance_summaries (run_id, position, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS trial_sessions (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                trial_id TEXT COLLATE "C" NOT NULL,
                session_index INTEGER NOT NULL,
                message_count INTEGER NOT NULL,
                turn_count INTEGER NOT NULL,
                tool_call_count INTEGER NOT NULL,
                malformed_calls INTEGER NOT NULL,
                iteration_limit_reached BOOLEAN NOT NULL,
                transcript_payload_id TEXT COLLATE "C",
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_trial_sessions_tenant_id_created_utc_id ON trial_sessions (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_trial_sessions_run_id_session_index_id ON trial_sessions (run_id, session_index, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_trial_sessions_trial_id ON trial_sessions (trial_id)
            """,

            """
            CREATE TABLE IF NOT EXISTS turns (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                trial_id TEXT COLLATE "C" NOT NULL,
                session_id TEXT COLLATE "C" NOT NULL,
                turn_index INTEGER NOT NULL,
                input_chars INTEGER NOT NULL,
                output_chars INTEGER NOT NULL,
                tool_steps INTEGER NOT NULL,
                start_offset_ms DOUBLE PRECISION,
                duration_ms DOUBLE PRECISION,
                model_ms DOUBLE PRECISION,
                tool_ms DOUBLE PRECISION,
                iteration_limit_reached BOOLEAN NOT NULL,
                input_payload_id TEXT COLLATE "C",
                output_payload_id TEXT COLLATE "C",
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_turns_tenant_id_created_utc_id ON turns (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_turns_run_id_turn_index_id ON turns (run_id, turn_index, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_turns_trial_id ON turns (trial_id)
            """,

            """
            CREATE TABLE IF NOT EXISTS model_requests (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                trial_id TEXT COLLATE "C",
                turn_id TEXT COLLATE "C",
                check_id TEXT COLLATE "C",
                purpose TEXT COLLATE "C" NOT NULL,
                provider TEXT COLLATE "C",
                requested_model TEXT COLLATE "C",
                served_model TEXT COLLATE "C",
                endpoint_host TEXT COLLATE "C",
                streaming_mode TEXT COLLATE "C",
                streamed BOOLEAN,
                message_count INTEGER NOT NULL,
                tool_definition_count INTEGER NOT NULL,
                tool_definition_bytes BIGINT NOT NULL,
                estimated_input_tokens BIGINT,
                sampling TEXT COLLATE "C" NOT NULL,
                start_offset_ms DOUBLE PRECISION,
                duration_ms DOUBLE PRECISION,
                attempts INTEGER NOT NULL,
                status TEXT COLLATE "C" NOT NULL,
                finish_reason TEXT COLLATE "C",
                refused_by TEXT COLLATE "C",
                input_tokens BIGINT,
                output_tokens BIGINT,
                cached_input_tokens BIGINT,
                cache_write_tokens BIGINT,
                reasoning_tokens BIGINT,
                tokens_source TEXT COLLATE "C",
                cost_usd NUMERIC(20,8),
                error_class TEXT COLLATE "C",
                request_payload_id TEXT COLLATE "C",
                response_payload_id TEXT COLLATE "C",
                missing TEXT COLLATE "C" NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_model_requests_tenant_id_created_utc_id ON model_requests (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_model_requests_run_id_start_offset_ms_id ON model_requests (run_id, start_offset_ms, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_model_requests_trial_id ON model_requests (trial_id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_model_requests_tenant_id_created_utc ON model_requests (tenant_id, created_utc)
            """,

            """
            CREATE TABLE IF NOT EXISTS request_attempts (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                request_id TEXT COLLATE "C" NOT NULL,
                trial_id TEXT COLLATE "C",
                number INTEGER NOT NULL,
                start_offset_ms DOUBLE PRECISION,
                limiter_wait_ms DOUBLE PRECISION,
                rate_limit_wait_ms DOUBLE PRECISION,
                connection_opened BOOLEAN,
                dns_ms DOUBLE PRECISION,
                connect_ms DOUBLE PRECISION,
                tls_ms DOUBLE PRECISION,
                headers_ms DOUBLE PRECISION,
                first_byte_ms DOUBLE PRECISION,
                first_reasoning_ms DOUBLE PRECISION,
                first_text_ms DOUBLE PRECISION,
                first_tool_call_ms DOUBLE PRECISION,
                first_output_ms DOUBLE PRECISION,
                last_output_ms DOUBLE PRECISION,
                total_ms DOUBLE PRECISION,
                gap_median_ms DOUBLE PRECISION,
                gap_p95_ms DOUBLE PRECISION,
                gap_max_ms DOUBLE PRECISION,
                output_parts INTEGER,
                request_bytes BIGINT,
                response_bytes BIGINT,
                http_version TEXT COLLATE "C",
                status_code INTEGER,
                response_headers TEXT COLLATE "C" NOT NULL,
                provider_request_id TEXT COLLATE "C",
                error_class TEXT COLLATE "C",
                error TEXT COLLATE "C",
                retry_decision TEXT COLLATE "C",
                retry_delay_ms DOUBLE PRECISION,
                finish_reason TEXT COLLATE "C",
                request_payload_id TEXT COLLATE "C",
                response_payload_id TEXT COLLATE "C",
                missing TEXT COLLATE "C" NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_request_attempts_tenant_id_created_utc_id ON request_attempts (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_request_attempts_run_id_start_offset_ms_id ON request_attempts (run_id, start_offset_ms, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_request_attempts_request_id ON request_attempts (request_id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_request_attempts_tenant_id_created_utc ON request_attempts (tenant_id, created_utc)
            """,

            """
            CREATE TABLE IF NOT EXISTS tool_calls (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                trial_id TEXT COLLATE "C" NOT NULL,
                session_id TEXT COLLATE "C",
                turn_index INTEGER NOT NULL,
                step INTEGER NOT NULL,
                position INTEGER NOT NULL,
                name TEXT COLLATE "C" NOT NULL,
                arguments_preview TEXT COLLATE "C",
                result_preview TEXT COLLATE "C",
                arguments_payload_id TEXT COLLATE "C",
                result_payload_id TEXT COLLATE "C",
                result_bytes BIGINT NOT NULL,
                is_error BOOLEAN NOT NULL,
                malformed BOOLEAN NOT NULL,
                exit_code INTEGER,
                start_offset_ms DOUBLE PRECISION,
                duration_ms DOUBLE PRECISION,
                repeated_count INTEGER NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_tool_calls_tenant_id_created_utc_id ON tool_calls (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_tool_calls_run_id_position_id ON tool_calls (run_id, position, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_tool_calls_trial_id ON tool_calls (trial_id)
            """,

            """
            CREATE TABLE IF NOT EXISTS workspace_commands (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                trial_id TEXT COLLATE "C",
                position INTEGER NOT NULL,
                executable TEXT COLLATE "C" NOT NULL,
                arguments TEXT COLLATE "C" NOT NULL,
                working_directory TEXT COLLATE "C",
                environment_names TEXT COLLATE "C" NOT NULL,
                exit_code INTEGER,
                start_offset_ms DOUBLE PRECISION,
                duration_ms DOUBLE PRECISION,
                cpu_ms DOUBLE PRECISION,
                peak_memory_bytes BIGINT,
                timed_out BOOLEAN NOT NULL,
                truncated BOOLEAN NOT NULL,
                stdout_bytes BIGINT NOT NULL,
                stderr_bytes BIGINT NOT NULL,
                stdout_payload_id TEXT COLLATE "C",
                stderr_payload_id TEXT COLLATE "C",
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_workspace_commands_tenant_id_created_utc_id ON workspace_commands (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_workspace_commands_run_id_position_id ON workspace_commands (run_id, position, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_workspace_commands_trial_id ON workspace_commands (trial_id)
            """,

            """
            CREATE TABLE IF NOT EXISTS file_changes (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                trial_id TEXT COLLATE "C" NOT NULL,
                session_id TEXT COLLATE "C",
                position INTEGER NOT NULL,
                path TEXT COLLATE "C" NOT NULL,
                operation TEXT COLLATE "C" NOT NULL,
                size_before BIGINT,
                size_after BIGINT,
                hash_before TEXT COLLATE "C",
                hash_after TEXT COLLATE "C",
                lines_before INTEGER,
                lines_after INTEGER,
                byte_order_mark BOOLEAN,
                line_endings TEXT COLLATE "C",
                before_payload_id TEXT COLLATE "C",
                after_payload_id TEXT COLLATE "C",
                diff_payload_id TEXT COLLATE "C",
                lines_added INTEGER,
                lines_removed INTEGER,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_file_changes_tenant_id_created_utc_id ON file_changes (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_file_changes_run_id_position_id ON file_changes (run_id, position, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_file_changes_trial_id ON file_changes (trial_id)
            """,

            """
            CREATE TABLE IF NOT EXISTS harness_events (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                trial_id TEXT COLLATE "C" NOT NULL,
                sequence BIGINT NOT NULL,
                event_type TEXT COLLATE "C" NOT NULL,
                offset_ms DOUBLE PRECISION,
                payload_id TEXT COLLATE "C",
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_harness_events_tenant_id_created_utc_id ON harness_events (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_harness_events_run_id_sequence_id ON harness_events (run_id, sequence, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_harness_events_trial_id ON harness_events (trial_id)
            """,

            """
            CREATE TABLE IF NOT EXISTS payloads (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                hash TEXT COLLATE "C" NOT NULL,
                size_bytes BIGINT NOT NULL,
                stored_bytes BIGINT NOT NULL,
                content_type TEXT COLLATE "C" NOT NULL,
                sensitivity TEXT COLLATE "C" NOT NULL,
                expired_utc TIMESTAMPTZ,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_payloads_tenant_id_created_utc_id ON payloads (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_payloads_tenant_id_hash ON payloads (tenant_id, hash)
            """,

            """
            CREATE TABLE IF NOT EXISTS payload_references (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                payload_id TEXT COLLATE "C" NOT NULL REFERENCES payloads (id) ON DELETE CASCADE,
                run_id TEXT COLLATE "C",
                owner_type TEXT COLLATE "C" NOT NULL,
                owner_id TEXT COLLATE "C" NOT NULL,
                field TEXT COLLATE "C" NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_payload_references_tenant_id_created_utc_id ON payload_references (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_payload_references_payload_id ON payload_references (payload_id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_payload_references_run_id ON payload_references (run_id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_payload_references_owner_type_owner_id ON payload_references (owner_type, owner_id)
            """,

            """
            CREATE TABLE IF NOT EXISTS baselines (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT COLLATE "C" NOT NULL,
                description TEXT COLLATE "C",
                run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                subject_id TEXT COLLATE "C",
                updated_utc TIMESTAMPTZ NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_baselines_tenant_id_name ON baselines (tenant_id, LOWER(name))
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_baselines_tenant_id_created_utc_id ON baselines (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_baselines_run_id ON baselines (run_id)
            """,

            """
            CREATE TABLE IF NOT EXISTS comparisons (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C" NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT COLLATE "C" NOT NULL,
                baseline_run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                candidate_run_id TEXT COLLATE "C" NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                baseline_id TEXT COLLATE "C",
                tolerance DOUBLE PRECISION NOT NULL,
                regression BOOLEAN NOT NULL,
                result TEXT COLLATE "C" NOT NULL,
                warnings TEXT COLLATE "C" NOT NULL,
                report TEXT COLLATE "C",
                updated_utc TIMESTAMPTZ NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_comparisons_tenant_id_created_utc_id ON comparisons (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_comparisons_baseline_run_id ON comparisons (baseline_run_id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_comparisons_candidate_run_id ON comparisons (candidate_run_id)
            """,

            """
            CREATE TABLE IF NOT EXISTS jobs (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C",
                kind TEXT COLLATE "C" NOT NULL,
                state TEXT COLLATE "C" NOT NULL,
                purpose_key TEXT COLLATE "C",
                payload TEXT COLLATE "C" NOT NULL,
                cursor TEXT COLLATE "C",
                progress_done BIGINT NOT NULL,
                progress_total BIGINT,
                attempts INTEGER NOT NULL,
                max_attempts INTEGER NOT NULL,
                cancel_requested BOOLEAN NOT NULL,
                lease_owner TEXT COLLATE "C",
                lease_until_utc TIMESTAMPTZ,
                run_id TEXT COLLATE "C",
                payload_id TEXT COLLATE "C",
                file_name TEXT COLLATE "C",
                error_code TEXT COLLATE "C",
                error_message TEXT COLLATE "C",
                created_by_user_id TEXT COLLATE "C",
                started_utc TIMESTAMPTZ,
                completed_utc TIMESTAMPTZ,
                updated_utc TIMESTAMPTZ NOT NULL,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_jobs_tenant_id_created_utc_id ON jobs (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_jobs_state_created_utc ON jobs (state, created_utc)
            """,

            """
            CREATE TABLE IF NOT EXISTS request_history (
                id TEXT COLLATE "C" NOT NULL PRIMARY KEY,
                tenant_id TEXT COLLATE "C",
                user_id TEXT COLLATE "C",
                credential_id TEXT COLLATE "C",
                principal TEXT COLLATE "C",
                method TEXT COLLATE "C" NOT NULL,
                path TEXT COLLATE "C" NOT NULL,
                url TEXT COLLATE "C" NOT NULL,
                status_code INTEGER NOT NULL,
                duration_ms DOUBLE PRECISION NOT NULL,
                source_ip TEXT COLLATE "C",
                request_id TEXT COLLATE "C",
                trace_id TEXT COLLATE "C",
                request_headers TEXT COLLATE "C" NOT NULL,
                request_body TEXT COLLATE "C",
                request_body_bytes BIGINT NOT NULL,
                request_body_truncated BOOLEAN NOT NULL,
                response_headers TEXT COLLATE "C" NOT NULL,
                response_body TEXT COLLATE "C",
                response_body_bytes BIGINT NOT NULL,
                response_body_truncated BOOLEAN NOT NULL,
                completed_utc TIMESTAMPTZ,
                created_utc TIMESTAMPTZ NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_request_history_tenant_id_created_utc_id ON request_history (tenant_id, created_utc, id)
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_request_history_created_utc ON request_history (created_utc)
            """
        };
    }
}
