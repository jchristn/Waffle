namespace Waffle.Generators.Code.Sql
{
    /// <summary>
    /// A wrong query for a question, with one usual mistake.
    /// </summary>
    internal sealed class SqlSlip
    {
        internal string Sql { get; }

        /// <summary>
        /// Whether only the order of the rows is wrong.
        /// </summary>
        internal bool OrderOnly { get; }

        /// <summary>
        /// Whether its result is the same in every database, so that one can be asked what it returns.
        /// </summary>
        internal bool Readable { get; }

        internal SqlSlip(string sql, bool orderOnly = false, bool readable = true)
        {
            Sql = sql;
            OrderOnly = orderOnly;
            Readable = readable;
        }
    }
}
