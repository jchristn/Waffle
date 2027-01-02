namespace Waffle.Generators.Code.Sql
{
    using System;
    using System.Globalization;

    /// <summary>
    /// A row of the second table of a code.sql test.
    /// </summary>
    internal sealed class SqlEvent
    {
        internal int Id { get; }

        internal int? Person { get; }

        internal DateTime Date { get; }

        internal int? Amount { get; }

        internal string State { get; }

        internal string Day
        {
            get { return Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        }

        internal SqlEvent(int id, int? person, DateTime date, int? amount, string state)
        {
            Id = id;
            Person = person;
            Date = date;
            Amount = amount;
            State = state;
        }
    }
}
