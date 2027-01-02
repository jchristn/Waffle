namespace Waffle.Generators.Code.Sql
{
    using System.Collections.Generic;

    /// <summary>
    /// What a query gave: its rows, or the reason why it has none.
    /// </summary>
    internal sealed class SqlOutcome
    {
        /// <summary>
        /// Rows in the order in which the query gave them. A value is null, a long, a double, a string or a byte array.
        /// </summary>
        internal List<List<object?>> Rows { get; } = new List<List<object?>>();

        /// <summary>
        /// Why the query was refused or stopped. Null when it ran to its end.
        /// </summary>
        internal string? Problem { get; set; } = null;
    }
}
