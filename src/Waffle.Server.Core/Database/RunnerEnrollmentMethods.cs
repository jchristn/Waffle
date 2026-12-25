namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database.Tables;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Storage of runner enrollments.
    /// </summary>
    internal sealed class RunnerEnrollmentMethods : EntityMethods<RunnerEnrollment>, IRunnerEnrollmentMethods
    {
        internal RunnerEnrollmentMethods(DatabaseBase database) : base(database, RunnerEnrollmentTable.Map)
        {
        }

        /// <inheritdoc />
        public Task<RunnerEnrollment?> ReadByTokenHashAsync(string tokenHash, CancellationToken token = default)
        {
            Require.NotBlank(tokenHash, nameof(tokenHash));
            return FirstAsync(TenantScope.All, "token_hash", tokenHash, token);
        }

        /// <inheritdoc />
        public Task<bool> RedeemAsync(string enrollmentId, Runner runner, DateTime utc, CancellationToken token = default)
        {
            Require.NotBlank(enrollmentId, nameof(enrollmentId));
            Require.NotNull(runner, nameof(runner));
            DateTime now = Require.Utc(utc);
            return Database.WriteAsync(async sql =>
            {
                // The condition makes this the only use, also when two requests come at once.
                if (await sql.ExecuteAsync("UPDATE runner_enrollments SET used_utc = @p0, runner_id = @p1 WHERE id = @p2 AND used_utc IS NULL AND expires_utc > @p0", now, runner.Id, enrollmentId).ConfigureAwait(false) < 1) return false;
                await sql.ExecuteAsync("UPDATE runners SET name = SUBSTR(name, 1, 80) || ' (revoked ' || SUBSTR(id, LENGTH(id) - 7) || ')' WHERE tenant_id = @p0 AND name = @p1 AND state = @p2", runner.TenantId, runner.Name, "revoked").ConfigureAwait(false);
                await TableSql.InsertAsync(sql, RunnerTable.Map, new List<Runner> { runner }).ConfigureAwait(false);
                return true;
            }, token);
        }
    }
}
