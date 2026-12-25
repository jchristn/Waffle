namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database.Tables;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal sealed class JobMethods : EntityMethods<Job>, IJobMethods
    {
        internal JobMethods(DatabaseBase database) : base(database, JobTable.Map)
        {
        }

        public Task<Job?> ClaimAsync(string owner, DateTime leaseUntilUtc, CancellationToken token = default)
        {
            leaseUntilUtc = Require.Utc(leaseUntilUtc);
            Require.NotBlank(owner, nameof(owner));
            return Database.WriteAsync(async sql =>
            {
                DateTime now = Require.Now();
                SqlConditions waiting = new SqlConditions();
                waiting.Raw("(state = " + waiting.Add(JobStateEnum.Queued) + " OR (state = " + waiting.Add(JobStateEnum.Running) + " AND lease_until_utc < " + waiting.Add(now) + "))");
                foreach (Job job in await TableSql.SelectAsync(sql, Table, waiting, " ORDER BY created_utc, id LIMIT 10", true).ConfigureAwait(false))
                {
                    // The condition repeats what was read, so that a second server loses the race.
                    int taken = await sql.ExecuteAsync("UPDATE jobs SET state = @p0, lease_owner = @p1, lease_until_utc = @p2, attempts = attempts + 1, started_utc = COALESCE(started_utc, @p3), updated_utc = @p3 WHERE id = @p4 AND state = @p5 AND attempts = @p6",
                        JobStateEnum.Running, owner, leaseUntilUtc, now, job.Id, job.State, job.Attempts).ConfigureAwait(false);
                    if (taken > 0) return await OneAsync(sql, job.Id).ConfigureAwait(false);
                }
                return null;
            }, token);
        }

        public Task<Job?> RenewAsync(Job job, string owner, DateTime leaseUntilUtc, CancellationToken token = default)
        {
            leaseUntilUtc = Require.Utc(leaseUntilUtc);
            Require.NotNull(job, nameof(job));
            Require.NotBlank(owner, nameof(owner));
            return Database.WriteAsync(async sql =>
            {
                int held = await sql.ExecuteAsync("UPDATE jobs SET lease_until_utc = @p0, progress_done = @p1, progress_total = @p2, cursor = @p3, updated_utc = @p4 WHERE id = @p5 AND lease_owner = @p6 AND state = @p7",
                    leaseUntilUtc, job.ProgressDone, job.ProgressTotal, job.Cursor, Require.Now(), job.Id, owner, JobStateEnum.Running).ConfigureAwait(false);
                return held > 0 ? await OneAsync(sql, job.Id).ConfigureAwait(false) : null;
            }, token);
        }

        public Task<bool> FinishAsync(Job job, string owner, CancellationToken token = default)
        {
            Require.NotNull(job, nameof(job));
            Require.NotBlank(owner, nameof(owner));
            return Database.WriteAsync(async sql =>
            {
                long held = await sql.ScalarAsync("SELECT COUNT(*) FROM jobs WHERE id = @p0 AND lease_owner = @p1 AND state = @p2", new object?[] { job.Id, owner, JobStateEnum.Running }).ConfigureAwait(false);
                if (held < 1) return false;
                job.LeaseOwner = null;
                job.LeaseUntilUtc = null;
                job.UpdatedUtc = Require.Now();
                return await TableSql.UpdateAsync(sql, Table, job).ConfigureAwait(false);
            }, token);
        }

        public Task<Job?> CancelAsync(string id, CancellationToken token = default)
        {
            Require.NotBlank(id, nameof(id));
            return Database.WriteAsync(async sql =>
            {
                DateTime now = Require.Now();
                int changed = await sql.ExecuteAsync("UPDATE jobs SET state = @p0, cancel_requested = @p1, completed_utc = @p2, updated_utc = @p2 WHERE id = @p3 AND state = @p4", JobStateEnum.Cancelled, true, now, id, JobStateEnum.Queued).ConfigureAwait(false);
                if (changed < 1) changed = await sql.ExecuteAsync("UPDATE jobs SET cancel_requested = @p0, updated_utc = @p1 WHERE id = @p2 AND state = @p3", true, now, id, JobStateEnum.Running).ConfigureAwait(false);
                return changed < 1 ? null : await OneAsync(sql, id).ConfigureAwait(false);
            }, token);
        }

        public async Task<Job?> ReadActiveAsync(string purposeKey, CancellationToken token = default)
        {
            Require.NotBlank(purposeKey, nameof(purposeKey));
            SqlConditions conditions = new SqlConditions();
            conditions.Equal("purpose_key", purposeKey);
            conditions.In("state", new List<JobStateEnum> { JobStateEnum.Queued, JobStateEnum.Running });
            List<Job> found = await Database.ReadAsync(sql => TableSql.SelectAsync(sql, Table, conditions, " ORDER BY created_utc, id LIMIT 1", true), token).ConfigureAwait(false);
            return found.FirstOrDefault();
        }

        /// <inheritdoc />
        public Task<Job?> RequeueAsync(string id, CancellationToken token = default)
        {
            Require.NotBlank(id, nameof(id));
            return Database.WriteAsync(async sql =>
            {
                int changed = await sql.ExecuteAsync("UPDATE jobs SET state = @p0, attempts = 0, cancel_requested = @p1, error_code = NULL, error_message = NULL, completed_utc = NULL, progress_done = 0, updated_utc = @p2 WHERE id = @p3 AND state IN (@p4, @p5)",
                    JobStateEnum.Queued, false, Require.Now(), id, JobStateEnum.Failed, JobStateEnum.Cancelled).ConfigureAwait(false);
                return changed < 1 ? null : await OneAsync(sql, id).ConfigureAwait(false);
            }, token);
        }

        /// <inheritdoc />
        public Task<long> DeleteEndedAsync(DateTime utc, CancellationToken token = default)
        {
            utc = Require.Utc(utc);
            return Database.WriteAsync(async sql =>
            {
                object?[] values = new object?[] { JobStateEnum.Completed, JobStateEnum.Failed, JobStateEnum.Cancelled, utc };
                string ended = " state IN (@p0, @p1, @p2) AND completed_utc < @p3";
                await sql.ExecuteAsync("DELETE FROM payload_references WHERE owner_type = 'job' AND owner_id IN (SELECT id FROM jobs WHERE" + ended + ")", values).ConfigureAwait(false);
                return (long)await sql.ExecuteAsync("DELETE FROM jobs WHERE" + ended, values).ConfigureAwait(false);
            }, token);
        }

        private async Task<Job?> OneAsync(SqlSession sql, string id)
        {
            SqlConditions conditions = new SqlConditions();
            conditions.Equal("id", id);
            return (await TableSql.SelectAsync(sql, Table, conditions, "", true).ConfigureAwait(false)).FirstOrDefault();
        }
    }
}
