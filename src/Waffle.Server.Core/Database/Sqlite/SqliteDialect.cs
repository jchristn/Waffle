namespace Waffle.Server.Core.Database.Sqlite
{
    using System;
    using System.Data.Common;
    using System.Globalization;
    using Microsoft.Data.Sqlite;

    internal sealed class SqliteDialect : SqlDialect
    {
        internal override string TimeFloor
        {
            get { return "''"; }
        }

        internal override string Day(string column)
        {
            return "substr(" + column + ", 1, 10)";
        }

        internal override string EpochSeconds(string column)
        {
            return "CAST(strftime('%s', " + column + ") AS INTEGER)";
        }

        internal override bool IsUniqueViolation(DbException exception)
        {
            return exception is SqliteException e && (e.SqliteExtendedErrorCode == 2067 || e.SqliteExtendedErrorCode == 1555);
        }

        internal override string UniqueIndex(DbException exception)
        {
            // An index with an expression is named, such as index 'ux_tenants_name'. Others are told by their columns.
            return exception.Message;
        }

        internal override bool IsForeignKeyViolation(DbException exception)
        {
            return exception is SqliteException e && e.SqliteExtendedErrorCode == 787;
        }

        internal override bool IsUnavailable(DbException exception)
        {
            // Busy, locked, input or output error, disk full, cannot open.
            return exception is SqliteException e && (e.SqliteErrorCode == 5 || e.SqliteErrorCode == 6 || e.SqliteErrorCode == 10 || e.SqliteErrorCode == 13 || e.SqliteErrorCode == 14);
        }

        internal override object Flag(bool value)
        {
            return value ? 1L : 0L;
        }

        internal override object Time(DateTime value)
        {
            return value.ToString(RowReader.TimeFormat, CultureInfo.InvariantCulture);
        }

        internal override object Money(decimal value)
        {
            return (double)value;
        }
    }
}
