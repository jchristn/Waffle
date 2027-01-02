namespace Waffle.Generators.Code.Sql
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A question about the two tables: a right query, wrong ones, and the rows that each of them gives, worked out in C#
    /// without SQLite.
    /// </summary>
    internal sealed class SqlTask
    {
        internal string Name { get; }

        /// <summary>
        /// The question without the sentence about the order.
        /// </summary>
        internal string Question { get; }

        internal string Columns { get; }

        /// <summary>
        /// The order, as the end of "Order the rows by ...".
        /// </summary>
        internal string Order { get; }

        internal string Sql { get; }

        internal List<SqlSlip> Slips { get; }

        /// <summary>
        /// Rows of the right query for -1, and of a wrong one for its position.
        /// </summary>
        internal Func<SqlData, int, List<object?[]>> Rows { get; }

        /// <summary>
        /// Whether a city can be NULL, and so on for the other columns.
        /// </summary>
        internal bool NoCity { get; set; } = false;

        internal bool NoPerson { get; set; } = false;

        internal bool NoAmount { get; set; } = false;

        internal SqlTask(SqlTheme theme, string name, string question, string columns, string order, string sql, List<SqlSlip> slips, Func<SqlData, int, List<object?[]>> rows)
        {
            Name = name;
            Question = theme.Fill(question);
            Columns = theme.Fill(columns);
            Order = theme.Fill(order);
            Sql = theme.Fill(sql);
            Slips = slips.ConvertAll(s => new SqlSlip(theme.Fill(s.Sql), s.OrderOnly, s.Readable));
            Rows = rows;
        }
    }
}
