namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database.Tables;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    internal sealed class RequestHistoryMethods : EntityMethods<RequestHistoryEntry>, IRequestHistoryMethods
    {
        internal RequestHistoryMethods(DatabaseBase database) : base(database, RequestHistoryEntryTable.Map)
        {
        }

        public async Task<RequestHistorySummary> SummarizeAsync(TenantScope scope, RequestHistorySummaryQuery query, CancellationToken token = default)
        {
            Require.NotNull(scope, nameof(scope));
            Require.NotNull(query, nameof(query));
            DateTime to = query.ToUtc ?? Require.Now();
            DateTime from = query.FromUtc ?? to.AddDays(-1);
            if (to <= from) throw ServerException.Invalid("toUtc", "invalid", "The end must be after the start.");
            long seconds = (query.BucketMinutes ?? 15) * 60L;
            long first = Epoch(from) / seconds;
            // The last bucket holds the moment just before the end, also when the end is a part of a second into it.
            long last = Epoch(to.AddTicks(-1)) / seconds + 1;
            if (last - first > 1000) throw ServerException.Invalid("bucketMinutes", "outOfRange", "The range has more than 1,000 buckets. Use longer buckets or a shorter range.");

            SqlConditions conditions = new SqlConditions();
            conditions.Tenant(Table.Mode, scope);
            conditions.AtLeast("created_utc", from);
            conditions.Below("created_utc", to);
            conditions.Equal("method", query.Method?.ToUpperInvariant());
            conditions.Equal("status_code", query.StatusCode);
            conditions.Equal("user_id", query.UserId);
            conditions.Search(Table.Search, query.Search);
            string bucket = Database.Dialect.EpochSeconds("created_utc") + " / " + seconds;
            string text = "SELECT " + bucket + ", SUM(CASE WHEN status_code < 400 THEN 1 ELSE 0 END), SUM(CASE WHEN status_code < 400 THEN 0 ELSE 1 END), SUM(duration_ms) FROM request_history" + conditions.Where + " GROUP BY " + bucket;

            RequestHistorySummary ret = new RequestHistorySummary();
            for (long i = first; i < last; i++) ret.Buckets.Add(new RequestHistoryBucket { BucketStartUtc = DateTime.UnixEpoch.AddSeconds(i * seconds), BucketEndUtc = DateTime.UnixEpoch.AddSeconds((i + 1) * seconds) });
            double duration = 0;
            await Database.ReadAsync(sql => sql.QueryAsync(text, conditions.Values, r =>
            {
                RequestHistoryBucket item = ret.Buckets[(int)(r.Long(0) - first)];
                item.SuccessCount = r.Long(1);
                item.FailureCount = r.Long(2);
                item.AverageDurationMs = r.Number(3) / (item.SuccessCount + item.FailureCount);
                ret.TotalSuccess += item.SuccessCount;
                ret.TotalFailure += item.FailureCount;
                duration += r.Number(3);
                return true;
            }), token).ConfigureAwait(false);
            ret.TotalCount = ret.TotalSuccess + ret.TotalFailure;
            ret.AverageDurationMs = ret.TotalCount < 1 ? 0 : duration / ret.TotalCount;
            return ret;
        }

        private static long Epoch(DateTime utc)
        {
            // Whole numbers, because a double cannot hold the last tick before a second.
            long ticks = (utc - DateTime.UnixEpoch).Ticks;
            long seconds = ticks / TimeSpan.TicksPerSecond;
            return ticks % TimeSpan.TicksPerSecond < 0 ? seconds - 1 : seconds;
        }
    }
}
