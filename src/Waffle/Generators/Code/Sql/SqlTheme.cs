namespace Waffle.Generators.Code.Sql
{
    using Waffle.Hashing;

    /// <summary>
    /// The words of the two tables of a code.sql test: people and what they did.
    /// </summary>
    internal sealed class SqlTheme
    {
        private static readonly string[][] _All = new string[][]
        {
            new string[] { "customers", "customer", "orders", "order", "total", "paid", "open", "cancelled" },
            new string[] { "members", "member", "rentals", "rental", "fee", "returned", "running", "cancelled" },
            new string[] { "patients", "patient", "visits", "visit", "cost", "billed", "planned", "missed" },
            new string[] { "guests", "guest", "bookings", "booking", "price", "stayed", "reserved", "refunded" },
            new string[] { "drivers", "driver", "trips", "trip", "distance", "finished", "started", "aborted" },
            new string[] { "students", "student", "lessons", "lesson", "price", "held", "planned", "skipped" }
        };

        internal string People { get; }

        internal string Person { get; }

        internal string Events { get; }

        internal string Event { get; }

        internal string Amount { get; }

        internal string Done { get; }

        internal string Open { get; }

        internal string Lost { get; }

        internal string Key
        {
            get { return Person + "_id"; }
        }

        private SqlTheme(string[] words)
        {
            People = words[0];
            Person = words[1];
            Events = words[2];
            Event = words[3];
            Amount = words[4];
            Done = words[5];
            Open = words[6];
            Lost = words[7];
        }

        internal static SqlTheme Pick(SeededRandom random)
        {
            return new SqlTheme(random.Pick(_All));
        }

        // {People}, {people}, {person}, {events}, {event}, {amount}, {done}, {open}, {lost} and {key} in a text.
        internal string Fill(string text)
        {
            return text.Replace("{People}", System.Char.ToUpperInvariant(People[0]) + People.Substring(1), System.StringComparison.Ordinal).Replace("{people}", People, System.StringComparison.Ordinal).Replace("{person}", Person, System.StringComparison.Ordinal).Replace("{events}", Events, System.StringComparison.Ordinal)
                .Replace("{event}", Event, System.StringComparison.Ordinal).Replace("{amount}", Amount, System.StringComparison.Ordinal).Replace("{done}", Done, System.StringComparison.Ordinal)
                .Replace("{open}", Open, System.StringComparison.Ordinal).Replace("{lost}", Lost, System.StringComparison.Ordinal).Replace("{key}", Key, System.StringComparison.Ordinal);
        }
    }
}
