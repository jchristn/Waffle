namespace Waffle.Server.Core.Database.Postgresql
{
    using System;
    using System.Data.Common;
    using System.Net.Sockets;
    using Npgsql;

    internal sealed class PostgresqlDialect : SqlDialect
    {
        internal override string TimeFloor
        {
            get { return "TIMESTAMPTZ '-infinity'"; }
        }

        internal override string Day(string column)
        {
            return "to_char(" + column + " AT TIME ZONE 'UTC', 'YYYY-MM-DD')";
        }

        internal override string EpochSeconds(string column)
        {
            return "CAST(floor(extract(epoch FROM " + column + ")) AS BIGINT)";
        }

        internal override bool IsUniqueViolation(DbException exception)
        {
            return exception is PostgresException e && e.SqlState == PostgresErrorCodes.UniqueViolation;
        }

        internal override string UniqueIndex(DbException exception)
        {
            return exception is PostgresException e ? e.ConstraintName ?? "" : "";
        }

        internal override bool IsForeignKeyViolation(DbException exception)
        {
            return exception is PostgresException e && e.SqlState == PostgresErrorCodes.ForeignKeyViolation;
        }

        internal override bool IsUnavailable(DbException exception)
        {
            if (exception is PostgresException e) return e.IsTransient || e.SqlState.StartsWith("08", StringComparison.Ordinal) || e.SqlState.StartsWith("57P", StringComparison.Ordinal) || e.SqlState.StartsWith("53", StringComparison.Ordinal);
            return exception is NpgsqlException n && (n.IsTransient || n.InnerException is SocketException || n.InnerException is TimeoutException || n.InnerException is System.IO.IOException);
        }

        internal override object Flag(bool value)
        {
            return value;
        }

        internal override object Time(DateTime value)
        {
            return value;
        }

        internal override object Money(decimal value)
        {
            return value;
        }
    }
}
