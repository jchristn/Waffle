namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Data.Common;
    using System.Globalization;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A connection, and a transaction for writes, for the length of one unit of work.
    /// </summary>
    internal sealed class SqlSession
    {
        private readonly DbConnection _Connection;
        private readonly DbTransaction? _Transaction;

        internal SqlDialect Dialect { get; }

        internal CancellationToken Token { get; }

        internal SqlSession(DbConnection connection, DbTransaction? transaction, SqlDialect dialect, CancellationToken token)
        {
            _Connection = Require.NotNull(connection, nameof(connection));
            _Transaction = transaction;
            Dialect = Require.NotNull(dialect, nameof(dialect));
            Token = token;
        }

        internal async Task<int> ExecuteAsync(string sql, params object?[] values)
        {
            using DbCommand command = Command(sql, values);
            return await command.ExecuteNonQueryAsync(Token).ConfigureAwait(false);
        }

        internal async Task<long> ScalarAsync(string sql, IReadOnlyList<object?> values)
        {
            using DbCommand command = Command(sql, values);
            object? value = await command.ExecuteScalarAsync(Token).ConfigureAwait(false);
            return value == null || value == DBNull.Value ? 0 : Convert.ToInt64(value, CultureInfo.InvariantCulture);
        }

        internal async Task<List<T>> QueryAsync<T>(string sql, IReadOnlyList<object?> values, Func<RowReader, T> read)
        {
            List<T> ret = new List<T>();
            using DbCommand command = Command(sql, values);
            using DbDataReader reader = await command.ExecuteReaderAsync(Token).ConfigureAwait(false);
            RowReader row = new RowReader(reader);
            while (await reader.ReadAsync(Token).ConfigureAwait(false)) ret.Add(read(row));
            return ret;
        }

        private DbCommand Command(string sql, IReadOnlyList<object?> values)
        {
            DbCommand command = _Connection.CreateCommand();
            command.CommandText = Require.NotBlank(sql, nameof(sql));
            command.Transaction = _Transaction;
            for (int i = 0; i < values.Count; i++)
            {
                DbParameter parameter = command.CreateParameter();
                parameter.ParameterName = "@p" + i.ToString(CultureInfo.InvariantCulture);
                parameter.Value = Dialect.Parameter(values[i]);
                command.Parameters.Add(parameter);
            }
            return command;
        }
    }
}
