namespace Waffle.Server.Core.Database.Sqlite.Queries
{
    using System.Collections.Generic;

    internal static class SchemaV1
    {
        internal static readonly IReadOnlyList<string> Statements = new List<string>
        {
            """
            CREATE TABLE IF NOT EXISTS tenants (
                id TEXT NOT NULL PRIMARY KEY,
                name TEXT NOT NULL,
                active INTEGER NOT NULL,
                protected INTEGER NOT NULL,
                allow_viewer_content INTEGER NOT NULL,
                updated_utc TEXT NOT NULL,
                created_utc TEXT NOT NULL
            )
            """,

            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_tenants_name ON tenants (LOWER(name))
            """,

            """
            CREATE TABLE IF NOT EXISTS users (
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                email TEXT NOT NULL,
                first_name TEXT,
                last_name TEXT,
                role TEXT NOT NULL,
                active INTEGER NOT NULL,
                protected INTEGER NOT NULL,
                password_hash TEXT NOT NULL,
                last_login_utc TEXT,
                updated_utc TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                user_id TEXT NOT NULL REFERENCES users (id) ON DELETE CASCADE,
                name TEXT NOT NULL,
                access_key TEXT NOT NULL,
                secret_hash TEXT NOT NULL,
                secret_last4 TEXT NOT NULL,
                role TEXT NOT NULL,
                active INTEGER NOT NULL,
                expires_utc TEXT,
                last_used_utc TEXT,
                updated_utc TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                user_id TEXT NOT NULL REFERENCES users (id) ON DELETE CASCADE,
                token_hash TEXT NOT NULL,
                source_ip TEXT,
                user_agent TEXT,
                expires_utc TEXT NOT NULL,
                last_used_utc TEXT,
                revoked_utc TEXT,
                revocation_reason TEXT,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT,
                event_type TEXT NOT NULL,
                outcome TEXT NOT NULL,
                user_id TEXT,
                credential_id TEXT,
                principal TEXT,
                method TEXT,
                path TEXT,
                resource_type TEXT,
                resource_id TEXT,
                resource_name TEXT,
                reason TEXT,
                status_code INTEGER,
                source_ip TEXT,
                request_id TEXT,
                trace_id TEXT,
                created_utc TEXT NOT NULL
            )
            """,

            """
            CREATE INDEX IF NOT EXISTS ix_audit_events_tenant_id_created_utc_id ON audit_events (tenant_id, created_utc, id)
            """,

            """
            CREATE TABLE IF NOT EXISTS secrets (
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT NOT NULL,
                description TEXT,
                last4 TEXT,
                value_encrypted TEXT NOT NULL,
                key_id TEXT,
                updated_utc TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT NOT NULL,
                description TEXT,
                access TEXT NOT NULL,
                provider TEXT,
                endpoint TEXT,
                model TEXT,
                auth TEXT NOT NULL,
                auth_header TEXT,
                secret_id TEXT,
                key_reference TEXT,
                headers TEXT NOT NULL,
                header_secrets TEXT NOT NULL,
                timeout_seconds INTEGER NOT NULL,
                enable_tools INTEGER NOT NULL,
                harness TEXT,
                command TEXT,
                runner_only INTEGER NOT NULL,
                input_price_per_million_tokens REAL,
                output_price_per_million_tokens REAL,
                labels TEXT NOT NULL,
                active INTEGER NOT NULL,
                last_test_utc TEXT,
                last_test_succeeded INTEGER,
                last_test_message TEXT,
                updated_utc TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT NOT NULL,
                description TEXT,
                subject_id TEXT NOT NULL REFERENCES subjects (id) ON DELETE CASCADE,
                family TEXT,
                kappa REAL,
                max_tokens INTEGER NOT NULL,
                max_retries INTEGER NOT NULL,
                active INTEGER NOT NULL,
                updated_utc TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT REFERENCES tenants (id) ON DELETE CASCADE,
                built_in INTEGER NOT NULL,
                name TEXT NOT NULL,
                description TEXT,
                hash TEXT NOT NULL,
                document TEXT,
                updated_utc TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT REFERENCES tenants (id) ON DELETE CASCADE,
                built_in INTEGER NOT NULL,
                name TEXT NOT NULL,
                description TEXT,
                hash TEXT NOT NULL,
                file_count INTEGER NOT NULL,
                size_bytes INTEGER NOT NULL,
                suite_count INTEGER NOT NULL,
                template_count INTEGER NOT NULL,
                dimensions TEXT NOT NULL,
                valid INTEGER NOT NULL,
                errors TEXT NOT NULL,
                updated_utc TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT REFERENCES tenants (id) ON DELETE CASCADE,
                suite_id TEXT NOT NULL REFERENCES suites (id) ON DELETE CASCADE,
                path TEXT NOT NULL,
                hash TEXT NOT NULL,
                size_bytes INTEGER NOT NULL,
                content TEXT,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT NOT NULL,
                description TEXT,
                version TEXT,
                language TEXT,
                hash TEXT NOT NULL,
                file_count INTEGER NOT NULL,
                size_bytes INTEGER NOT NULL,
                task_count INTEGER NOT NULL,
                valid INTEGER NOT NULL,
                errors TEXT NOT NULL,
                updated_utc TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                pack_id TEXT NOT NULL REFERENCES packs (id) ON DELETE CASCADE,
                path TEXT NOT NULL,
                hash TEXT NOT NULL,
                size_bytes INTEGER NOT NULL,
                payload_id TEXT,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT NOT NULL,
                labels TEXT NOT NULL,
                state TEXT NOT NULL,
                version TEXT,
                platform TEXT,
                capabilities TEXT NOT NULL,
                max_runs INTEGER NOT NULL,
                active_runs INTEGER NOT NULL,
                credential_hash TEXT NOT NULL,
                connected_utc TEXT,
                last_seen_utc TEXT,
                revoked_utc TEXT,
                updated_utc TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                runner_id TEXT NOT NULL REFERENCES runners (id) ON DELETE CASCADE,
                event_type TEXT NOT NULL,
                message TEXT,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT NOT NULL,
                labels TEXT NOT NULL,
                token_hash TEXT NOT NULL,
                expires_utc TEXT NOT NULL,
                used_utc TEXT,
                runner_id TEXT,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT NOT NULL,
                state TEXT NOT NULL,
                source TEXT NOT NULL,
                executor TEXT NOT NULL,
                executor_name TEXT,
                runner_id TEXT,
                subject_id TEXT,
                judge_id TEXT,
                profile_id TEXT,
                parent_run_id TEXT,
                created_by_user_id TEXT,
                idempotency_key TEXT,
                request_hash TEXT,
                request_document TEXT,
                selection TEXT NOT NULL,
                steps TEXT NOT NULL,
                record_names TEXT NOT NULL,
                subject_name TEXT,
                subject_access TEXT,
                provider TEXT,
                model TEXT,
                served_model TEXT,
                endpoint_host TEXT,
                harness TEXT,
                judge_model TEXT,
                configuration_hash TEXT,
                waffle_version TEXT,
                report_run_id TEXT,
                report_hash TEXT,
                report_payload_id TEXT,
                seed INTEGER,
                trials INTEGER NOT NULL,
                overall_score REAL,
                overall_low REAL,
                overall_high REAL,
                dimension_count INTEGER NOT NULL,
                case_count INTEGER NOT NULL,
                trial_count INTEGER NOT NULL,
                completed_trials INTEGER NOT NULL,
                error_count INTEGER NOT NULL,
                pack_trials INTEGER NOT NULL,
                completed_pack_trials INTEGER NOT NULL,
                passed_pack_trials INTEGER NOT NULL,
                not_applicable_count INTEGER NOT NULL,
                checks_total INTEGER NOT NULL,
                checks_passed INTEGER NOT NULL,
                input_tokens INTEGER NOT NULL,
                output_tokens INTEGER NOT NULL,
                requests INTEGER NOT NULL,
                retries INTEGER NOT NULL,
                judge_requests INTEGER NOT NULL,
                tokens_estimated INTEGER NOT NULL,
                estimated_cost_usd REAL,
                measurement_requests INTEGER NOT NULL,
                measurement_input_tokens INTEGER NOT NULL,
                measurement_output_tokens INTEGER NOT NULL,
                measurement_cost_usd REAL,
                judge_input_tokens INTEGER,
                judge_output_tokens INTEGER,
                judge_cost_usd REAL,
                pack_requests INTEGER NOT NULL,
                pack_input_tokens INTEGER NOT NULL,
                pack_output_tokens INTEGER NOT NULL,
                pack_cost_usd REAL,
                earlier_requests INTEGER NOT NULL,
                earlier_input_tokens INTEGER NOT NULL,
                earlier_output_tokens INTEGER NOT NULL,
                earlier_cost_usd REAL,
                earlier_judge_requests INTEGER NOT NULL,
                earlier_judge_input_tokens INTEGER NOT NULL,
                earlier_judge_output_tokens INTEGER NOT NULL,
                earlier_cost_without_judge_usd REAL,
                total_tokens INTEGER NOT NULL,
                total_cost_usd REAL,
                max_tokens INTEGER,
                max_cost_usd REAL,
                max_requests INTEGER,
                telemetry_level TEXT,
                capture_content INTEGER NOT NULL,
                telemetry_complete INTEGER NOT NULL,
                dropped_records INTEGER NOT NULL,
                complete INTEGER NOT NULL,
                incomplete_reason TEXT,
                error_code TEXT,
                error_message TEXT,
                warnings TEXT NOT NULL,
                strengths TEXT NOT NULL,
                weaknesses TEXT NOT NULL,
                messages TEXT NOT NULL,
                suite_hashes TEXT NOT NULL,
                labels TEXT NOT NULL,
                machine TEXT,
                operating_system TEXT,
                processor TEXT,
                runtime TEXT,
                command_line TEXT,
                epoch INTEGER NOT NULL,
                last_sequence INTEGER NOT NULL,
                pinned INTEGER NOT NULL,
                content_expired_utc TEXT,
                replay_blocked_by TEXT,
                queued_utc TEXT,
                started_utc TEXT,
                completed_utc TEXT,
                duration_ms INTEGER,
                updated_utc TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                step TEXT NOT NULL,
                scope TEXT,
                name TEXT NOT NULL,
                value TEXT,
                origin TEXT NOT NULL,
                origin_name TEXT,
                group_name TEXT NOT NULL,
                unit TEXT,
                affects_results INTEGER,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                name TEXT NOT NULL,
                status TEXT NOT NULL,
                started_utc TEXT,
                start_offset_ms REAL,
                duration_ms REAL,
                queued_ms REAL,
                active_ms REAL,
                item_count INTEGER NOT NULL,
                completed_count INTEGER NOT NULL,
                limit_reached TEXT,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                sequence INTEGER NOT NULL,
                kind TEXT NOT NULL,
                severity TEXT NOT NULL,
                code TEXT,
                message TEXT,
                parameters TEXT NOT NULL,
                case_id TEXT,
                trial_id TEXT,
                offset_ms REAL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                epoch INTEGER NOT NULL,
                kind TEXT NOT NULL,
                entry_key TEXT NOT NULL,
                document TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                name TEXT NOT NULL,
                value TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                dimension TEXT NOT NULL,
                name TEXT NOT NULL,
                score REAL,
                low REAL,
                high REAL,
                cases INTEGER NOT NULL,
                trials INTEGER NOT NULL,
                checks_total INTEGER NOT NULL,
                checks_passed INTEGER NOT NULL,
                checks_deterministic INTEGER NOT NULL,
                checks_judged INTEGER NOT NULL,
                checks_not_graded INTEGER NOT NULL,
                errors INTEGER NOT NULL,
                not_applicable INTEGER NOT NULL,
                confidence TEXT NOT NULL,
                confidence_reasons TEXT NOT NULL,
                trial_agreement REAL,
                paraphrase_spread REAL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                dimension TEXT NOT NULL,
                sub_dimension TEXT NOT NULL,
                score REAL,
                low REAL,
                high REAL,
                cases INTEGER NOT NULL,
                trials INTEGER NOT NULL,
                indicative INTEGER NOT NULL,
                trap_score REAL,
                control_score REAL,
                confidence TEXT NOT NULL,
                confidence_reasons TEXT NOT NULL,
                metrics TEXT NOT NULL,
                curve TEXT,
                grid TEXT,
                calibration TEXT,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                case_key TEXT NOT NULL,
                template TEXT NOT NULL,
                dimension TEXT NOT NULL,
                sub_dimension TEXT NOT NULL,
                kind TEXT NOT NULL,
                variant INTEGER NOT NULL,
                paraphrase_index INTEGER NOT NULL,
                parameters TEXT NOT NULL,
                status TEXT NOT NULL,
                reason TEXT,
                score REAL,
                pass_all INTEGER NOT NULL,
                pass_any INTEGER NOT NULL,
                trial_count INTEGER NOT NULL,
                error_count INTEGER NOT NULL,
                duration_ms INTEGER NOT NULL,
                input_tokens INTEGER NOT NULL,
                output_tokens INTEGER NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                case_id TEXT NOT NULL,
                case_key TEXT NOT NULL,
                template TEXT NOT NULL,
                dimension TEXT NOT NULL,
                sub_dimension TEXT NOT NULL,
                trial_number INTEGER NOT NULL,
                status TEXT NOT NULL,
                score REAL NOT NULL,
                started_utc TEXT,
                start_offset_ms REAL,
                duration_ms INTEGER NOT NULL,
                queue_ms REAL,
                model_ms REAL,
                tool_ms REAL,
                grading_ms REAL,
                setup_ms REAL,
                request_wait_ms REAL,
                retry_wait_ms REAL,
                first_output_wait_ms REAL,
                generating_ms REAL,
                response_ms REAL,
                cleanup_ms REAL,
                other_ms REAL,
                total_ms REAL,
                missing TEXT NOT NULL,
                input_tokens INTEGER NOT NULL,
                output_tokens INTEGER NOT NULL,
                cached_input_tokens INTEGER,
                cache_write_tokens INTEGER,
                reasoning_tokens INTEGER,
                requests INTEGER NOT NULL,
                retries INTEGER NOT NULL,
                error TEXT,
                error_class TEXT,
                stop_reason TEXT,
                checks_total INTEGER NOT NULL,
                checks_passed INTEGER NOT NULL,
                has_transcript INTEGER NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                trial_id TEXT NOT NULL,
                case_id TEXT NOT NULL,
                template TEXT NOT NULL,
                dimension TEXT NOT NULL,
                sub_dimension TEXT NOT NULL,
                check_key TEXT NOT NULL,
                status TEXT NOT NULL,
                grader TEXT NOT NULL,
                judged INTEGER NOT NULL,
                required INTEGER NOT NULL,
                group_name TEXT,
                confidence REAL,
                answered INTEGER,
                evidence TEXT,
                expected TEXT,
                observed TEXT,
                duration_ms REAL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                trial_id TEXT NOT NULL,
                check_id TEXT,
                vote_number INTEGER NOT NULL,
                judge_model TEXT,
                passed INTEGER,
                confidence REAL,
                evidence TEXT,
                request_id TEXT,
                prompt_payload_id TEXT,
                reply_payload_id TEXT,
                attempts INTEGER NOT NULL,
                parse_failures INTEGER NOT NULL,
                agreement REAL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                pack_id TEXT,
                pack_name TEXT NOT NULL,
                pack_hash TEXT,
                task TEXT NOT NULL,
                trial_number INTEGER NOT NULL,
                outcome TEXT NOT NULL,
                score REAL,
                reason TEXT,
                duration_ms REAL,
                trial_id TEXT,
                mutants TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                probe TEXT NOT NULL,
                workload TEXT,
                warmup INTEGER NOT NULL,
                concurrency INTEGER NOT NULL,
                exclusive INTEGER,
                target_input_tokens INTEGER,
                input_tokens INTEGER,
                output_tokens INTEGER,
                tokens_source TEXT,
                headers_ms REAL,
                first_byte_ms REAL,
                first_output_ms REAL,
                last_output_ms REAL,
                total_ms REAL,
                output_tokens_per_second REAL,
                end_to_end_tokens_per_second REAL,
                status TEXT NOT NULL,
                error TEXT,
                missing TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                probe TEXT NOT NULL,
                workload TEXT,
                metric TEXT NOT NULL,
                unit TEXT,
                concurrency INTEGER NOT NULL,
                sample_count INTEGER NOT NULL,
                failure_count INTEGER NOT NULL,
                minimum REAL,
                median REAL,
                mean REAL,
                maximum REAL,
                standard_deviation REAL,
                p95 REAL,
                p99 REAL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                trial_id TEXT NOT NULL,
                session_index INTEGER NOT NULL,
                message_count INTEGER NOT NULL,
                turn_count INTEGER NOT NULL,
                tool_call_count INTEGER NOT NULL,
                malformed_calls INTEGER NOT NULL,
                iteration_limit_reached INTEGER NOT NULL,
                transcript_payload_id TEXT,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                trial_id TEXT NOT NULL,
                session_id TEXT NOT NULL,
                turn_index INTEGER NOT NULL,
                input_chars INTEGER NOT NULL,
                output_chars INTEGER NOT NULL,
                tool_steps INTEGER NOT NULL,
                start_offset_ms REAL,
                duration_ms REAL,
                model_ms REAL,
                tool_ms REAL,
                iteration_limit_reached INTEGER NOT NULL,
                input_payload_id TEXT,
                output_payload_id TEXT,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                trial_id TEXT,
                turn_id TEXT,
                check_id TEXT,
                purpose TEXT NOT NULL,
                provider TEXT,
                requested_model TEXT,
                served_model TEXT,
                endpoint_host TEXT,
                streaming_mode TEXT,
                streamed INTEGER,
                message_count INTEGER NOT NULL,
                tool_definition_count INTEGER NOT NULL,
                tool_definition_bytes INTEGER NOT NULL,
                estimated_input_tokens INTEGER,
                sampling TEXT NOT NULL,
                start_offset_ms REAL,
                duration_ms REAL,
                attempts INTEGER NOT NULL,
                status TEXT NOT NULL,
                finish_reason TEXT,
                refused_by TEXT,
                input_tokens INTEGER,
                output_tokens INTEGER,
                cached_input_tokens INTEGER,
                cache_write_tokens INTEGER,
                reasoning_tokens INTEGER,
                tokens_source TEXT,
                cost_usd REAL,
                error_class TEXT,
                request_payload_id TEXT,
                response_payload_id TEXT,
                missing TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                request_id TEXT NOT NULL,
                trial_id TEXT,
                number INTEGER NOT NULL,
                start_offset_ms REAL,
                limiter_wait_ms REAL,
                rate_limit_wait_ms REAL,
                connection_opened INTEGER,
                dns_ms REAL,
                connect_ms REAL,
                tls_ms REAL,
                headers_ms REAL,
                first_byte_ms REAL,
                first_reasoning_ms REAL,
                first_text_ms REAL,
                first_tool_call_ms REAL,
                first_output_ms REAL,
                last_output_ms REAL,
                total_ms REAL,
                gap_median_ms REAL,
                gap_p95_ms REAL,
                gap_max_ms REAL,
                output_parts INTEGER,
                request_bytes INTEGER,
                response_bytes INTEGER,
                http_version TEXT,
                status_code INTEGER,
                response_headers TEXT NOT NULL,
                provider_request_id TEXT,
                error_class TEXT,
                error TEXT,
                retry_decision TEXT,
                retry_delay_ms REAL,
                finish_reason TEXT,
                request_payload_id TEXT,
                response_payload_id TEXT,
                missing TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                trial_id TEXT NOT NULL,
                session_id TEXT,
                turn_index INTEGER NOT NULL,
                step INTEGER NOT NULL,
                position INTEGER NOT NULL,
                name TEXT NOT NULL,
                arguments_preview TEXT,
                result_preview TEXT,
                arguments_payload_id TEXT,
                result_payload_id TEXT,
                result_bytes INTEGER NOT NULL,
                is_error INTEGER NOT NULL,
                malformed INTEGER NOT NULL,
                exit_code INTEGER,
                start_offset_ms REAL,
                duration_ms REAL,
                repeated_count INTEGER NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                trial_id TEXT,
                position INTEGER NOT NULL,
                executable TEXT NOT NULL,
                arguments TEXT NOT NULL,
                working_directory TEXT,
                environment_names TEXT NOT NULL,
                exit_code INTEGER,
                start_offset_ms REAL,
                duration_ms REAL,
                cpu_ms REAL,
                peak_memory_bytes INTEGER,
                timed_out INTEGER NOT NULL,
                truncated INTEGER NOT NULL,
                stdout_bytes INTEGER NOT NULL,
                stderr_bytes INTEGER NOT NULL,
                stdout_payload_id TEXT,
                stderr_payload_id TEXT,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                trial_id TEXT NOT NULL,
                session_id TEXT,
                position INTEGER NOT NULL,
                path TEXT NOT NULL,
                operation TEXT NOT NULL,
                size_before INTEGER,
                size_after INTEGER,
                hash_before TEXT,
                hash_after TEXT,
                lines_before INTEGER,
                lines_after INTEGER,
                byte_order_mark INTEGER,
                line_endings TEXT,
                before_payload_id TEXT,
                after_payload_id TEXT,
                diff_payload_id TEXT,
                lines_added INTEGER,
                lines_removed INTEGER,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                trial_id TEXT NOT NULL,
                sequence INTEGER NOT NULL,
                event_type TEXT NOT NULL,
                offset_ms REAL,
                payload_id TEXT,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                hash TEXT NOT NULL,
                size_bytes INTEGER NOT NULL,
                stored_bytes INTEGER NOT NULL,
                content_type TEXT NOT NULL,
                sensitivity TEXT NOT NULL,
                expired_utc TEXT,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                payload_id TEXT NOT NULL REFERENCES payloads (id) ON DELETE CASCADE,
                run_id TEXT,
                owner_type TEXT NOT NULL,
                owner_id TEXT NOT NULL,
                field TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT NOT NULL,
                description TEXT,
                run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                subject_id TEXT,
                updated_utc TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT NOT NULL REFERENCES tenants (id) ON DELETE CASCADE,
                name TEXT NOT NULL,
                baseline_run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                candidate_run_id TEXT NOT NULL REFERENCES runs (id) ON DELETE CASCADE,
                baseline_id TEXT,
                tolerance REAL NOT NULL,
                regression INTEGER NOT NULL,
                result TEXT NOT NULL,
                warnings TEXT NOT NULL,
                report TEXT,
                updated_utc TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT,
                kind TEXT NOT NULL,
                state TEXT NOT NULL,
                purpose_key TEXT,
                payload TEXT NOT NULL,
                cursor TEXT,
                progress_done INTEGER NOT NULL,
                progress_total INTEGER,
                attempts INTEGER NOT NULL,
                max_attempts INTEGER NOT NULL,
                cancel_requested INTEGER NOT NULL,
                lease_owner TEXT,
                lease_until_utc TEXT,
                run_id TEXT,
                payload_id TEXT,
                file_name TEXT,
                error_code TEXT,
                error_message TEXT,
                created_by_user_id TEXT,
                started_utc TEXT,
                completed_utc TEXT,
                updated_utc TEXT NOT NULL,
                created_utc TEXT NOT NULL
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
                id TEXT NOT NULL PRIMARY KEY,
                tenant_id TEXT,
                user_id TEXT,
                credential_id TEXT,
                principal TEXT,
                method TEXT NOT NULL,
                path TEXT NOT NULL,
                url TEXT NOT NULL,
                status_code INTEGER NOT NULL,
                duration_ms REAL NOT NULL,
                source_ip TEXT,
                request_id TEXT,
                trace_id TEXT,
                request_headers TEXT NOT NULL,
                request_body TEXT,
                request_body_bytes INTEGER NOT NULL,
                request_body_truncated INTEGER NOT NULL,
                response_headers TEXT NOT NULL,
                response_body TEXT,
                response_body_bytes INTEGER NOT NULL,
                response_body_truncated INTEGER NOT NULL,
                completed_utc TEXT,
                created_utc TEXT NOT NULL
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
