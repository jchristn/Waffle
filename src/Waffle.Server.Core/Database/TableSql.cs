namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Text;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Statements every table shares.
    /// </summary>
    internal static class TableSql
    {
        // Both databases allow more parameters than this in one statement.
        private const int _MaxParameters = 30000;
        private const int _MaxRows = 500;

        internal static async Task InsertAsync<T>(SqlSession sql, Table<T> table, IReadOnlyList<T> rows, string tail = "") where T : class, IEntity
        {
            int chunk = Math.Min(_MaxRows, _MaxParameters / table.Columns.Count);
            string head = "INSERT INTO " + table.Name + " (" + String.Join(", ", table.Columns.Select(c => c.Name)) + ") VALUES ";
            for (int start = 0; start < rows.Count; start += chunk)
            {
                SqlConditions values = new SqlConditions();
                StringBuilder text = new StringBuilder(head);
                int end = Math.Min(start + chunk, rows.Count);
                for (int i = start; i < end; i++)
                {
                    text.Append(i == start ? "(" : ", (").Append(String.Join(", ", table.Columns.Select(c => values.Add(c.Get(rows[i]))))).Append(')');
                }
                await sql.ExecuteAsync(text.Append(tail).ToString(), values.Values.ToArray()).ConfigureAwait(false);
            }
        }

        internal static async Task<bool> UpdateAsync<T>(SqlSession sql, Table<T> table, T row, IReadOnlyCollection<string>? without = null) where T : class, IEntity
        {
            SqlConditions values = new SqlConditions();
            string set = String.Join(", ", table.Columns.Where(c => c.Name != "id" && c.Name != "tenant_id" && c.Name != "created_utc" && without?.Contains(c.Name) != true).Select(c => c.Name + " = " + values.Add(c.Get(row))));
            string id = values.Add(row.Id);
            return await sql.ExecuteAsync("UPDATE " + table.Name + " SET " + set + " WHERE id = " + id, values.Values.ToArray()).ConfigureAwait(false) > 0;
        }

        internal static async Task<List<T>> SelectAsync<T>(SqlSession sql, Table<T> table, SqlConditions conditions, string tail, bool details) where T : class, IEntity, new()
        {
            List<Column<T>> columns = table.Select(details);
            string text = "SELECT " + String.Join(", ", columns.Select(c => c.Name)) + " FROM " + table.Name + conditions.Where + tail;
            return await sql.QueryAsync(text, conditions.Values, r =>
            {
                T item = new T();
                for (int i = 0; i < columns.Count; i++) columns[i].Set(item, r, i);
                return item;
            }).ConfigureAwait(false);
        }

        internal static SqlConditions Conditions<T>(Table<T> table, TenantScope scope, EnumerationQuery query) where T : class
        {
            SqlConditions ret = new SqlConditions();
            ret.Tenant(table.Mode, scope);
            if (query.ParentId != null)
            {
                if (table.Parent == null) throw new InvalidOperationException("Table " + table.Name + " has no parent.");
                ret.Equal(table.Parent, query.ParentId);
            }
            ret.AtLeast("created_utc", query.CreatedAfterUtc);
            ret.Below("created_utc", query.CreatedBeforeUtc);
            ret.Search(table.Search, query.Search);
            query.AddConditions(ret);
            return ret;
        }

        internal static async Task<EnumerationResult<T>> EnumerateAsync<T>(SqlSession sql, Table<T> table, TenantScope scope, EnumerationQuery query, bool details) where T : class, IEntity, new()
        {
            Stopwatch watch = Stopwatch.StartNew();
            EnumerationOrderEnum order = query.Ordering ?? table.DefaultOrder;
            string name = order.ToString();
            bool descending = name.EndsWith("Descending", StringComparison.Ordinal);
            SortKeyEnum key = Enum.Parse<SortKeyEnum>(name.Substring(0, name.Length - (descending ? "Descending" : "Ascending").Length));
            if (!table.Sorts.TryGetValue(key, out SortColumn? sort)) throw ServerException.Invalid("ordering", "invalid", "This list cannot be ordered by " + key.ToString().ToLowerInvariant() + ".");

            SqlConditions conditions = Conditions(table, scope, query);
            long total = await sql.ScalarAsync("SELECT COUNT(*) FROM " + table.Name + conditions.Where, conditions.Values).ConfigureAwait(false);
            string column = sql.Dialect.Sort(sort);
            string direction = descending ? " DESC" : " ASC";
            long after = total;
            long skip = query.Skip;
            if (query.ContinuationToken != null)
            {
                skip = 0;
                PageToken token = PageToken.Decode(query.ContinuationToken, order, sort);
                string left = sort.RankColumn == null ? "" : sort.RankSql(conditions) + ", ";
                string right = sort.RankColumn == null ? "" : conditions.Add(token.Rank) + ", ";
                conditions.Raw("(" + left + column + ", id) " + (descending ? "<" : ">") + " (" + right + sql.Dialect.SortValue(sort, token.Value, conditions) + ", " + conditions.Add(token.Id) + ")");
                after = await sql.ScalarAsync("SELECT COUNT(*) FROM " + table.Name + conditions.Where, conditions.Values).ConfigureAwait(false);
            }
            string tail = " ORDER BY " + (sort.RankColumn == null ? "" : sort.RankSql(conditions) + direction + ", ") + column + direction + ", id" + direction + " LIMIT " + conditions.Add(query.MaxResults) + " OFFSET " + conditions.Add(skip);
            List<T> page = await SelectAsync(sql, table, conditions, tail, details).ConfigureAwait(false);
            long remaining = Math.Max(after - skip - page.Count, 0);
            bool more = remaining > 0 && page.Count > 0;
            T? last = more ? page[page.Count - 1] : null;
            return new EnumerationResult<T>
            {
                MaxResults = query.MaxResults,
                Skip = skip,
                ContinuationToken = last == null ? null : PageToken.Encode(order, table.Column(sort.Name).Get(last), last.Id, sort.RankColumn == null ? null : sort.Rank(table.Column(sort.RankColumn).Get(last))),
                EndOfResults = !more,
                TotalRecords = total,
                RecordsRemaining = more ? remaining : 0,
                TotalMs = Math.Round(watch.Elapsed.TotalMilliseconds, 3),
                Objects = page
            };
        }
    }
}
