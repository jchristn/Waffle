namespace Waffle.Generators.Code.Sql
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The rows of both tables of a code.sql test.
    /// </summary>
    internal sealed class SqlData
    {
        private static readonly string[] _Cities = new string[] { "Oslo", "Porto", "Ghent", "Turin" };

        internal SqlTheme Theme { get; }

        internal List<SqlPerson> People { get; } = new List<SqlPerson>();

        internal List<SqlEvent> Events { get; } = new List<SqlEvent>();

        private SqlData(SqlTheme theme)
        {
            Theme = theme;
        }

        /// <summary>
        /// Draw rows. Days and amounts repeat, so that an order needs its second rule, and one of the people has no event.
        /// </summary>
        internal static SqlData Draw(SeededRandom random, SqlTheme theme, SqlTask task, int people, int events)
        {
            SqlData ret = new SqlData(theme);
            List<string> names = random.Sample(WordBank.Names, people);
            int id = random.Range(1, 9);
            foreach (string name in names)
            {
                ret.People.Add(new SqlPerson(id, name, task.NoCity && random.Next(4) == 0 ? null : random.Pick(_Cities)));
                id += random.Range(1, 3);
            }
            List<SqlPerson> active = ret.People.Take(people - 1).ToList();
            ret.People.Sort((a, b) => a.Id.CompareTo(b.Id));
            DateTime first = new DateTime(2026, 2, 20).AddDays(random.Range(0, 200));
            id = random.Range(20, 60);
            for (int i = 0; i < events; i++)
            {
                int? person = task.NoPerson && random.Next(4) == 0 ? null : random.Pick(active).Id;
                int? amount = task.NoAmount && random.Next(4) == 0 ? null : random.Range(2, 9) * 5;
                ret.Events.Add(new SqlEvent(id, person, first.AddDays(random.Range(0, 11)), amount, random.Pick(new string[] { theme.Done, theme.Done, theme.Open, theme.Lost })));
                id += random.Range(1, 2);
            }
            return ret;
        }

        internal string? NameOf(SqlEvent e)
        {
            return People.FirstOrDefault(p => p.Id == e.Person)?.Name;
        }

        /// <summary>
        /// The statements that make the tables.
        /// </summary>
        internal static string Schema(SqlTheme t, SqlTask task)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("CREATE TABLE ").Append(t.People).Append(" (\n  id INTEGER PRIMARY KEY,\n  name TEXT NOT NULL UNIQUE,\n  city TEXT").Append(task.NoCity ? " -- NULL when it is not known" : " NOT NULL").Append("\n);\n");
            sb.Append("CREATE TABLE ").Append(t.Events).Append(" (\n  id INTEGER PRIMARY KEY,\n  ").Append(t.Key).Append(" INTEGER").Append(task.NoPerson ? "" : " NOT NULL").Append(", -- ").Append(t.People).Append(".id").Append(task.NoPerson ? ", NULL when nobody is entered" : "");
            sb.Append("\n  day TEXT NOT NULL, -- YYYY-MM-DD\n  ").Append(t.Amount).Append(" INTEGER").Append(task.NoAmount ? ", -- a whole number, NULL while it is not known" : " NOT NULL, -- a whole number");
            sb.Append("\n  state TEXT NOT NULL -- '").Append(t.Done).Append("', '").Append(t.Open).Append("' or '").Append(t.Lost).Append("'\n);\n");
            return sb.ToString();
        }

        /// <summary>
        /// The statements that fill the tables.
        /// </summary>
        internal string Inserts()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("INSERT INTO ").Append(Theme.People).Append(" (id, name, city) VALUES\n").Append(String.Join(",\n", People.Select(p => "  (" + I(p.Id) + ", '" + p.Name + "', " + (p.City == null ? "NULL" : "'" + p.City + "'") + ")"))).Append(";\n");
            sb.Append("INSERT INTO ").Append(Theme.Events).Append(" (id, ").Append(Theme.Key).Append(", day, ").Append(Theme.Amount).Append(", state) VALUES\n");
            sb.Append(String.Join(",\n", Events.Select(e => "  (" + I(e.Id) + ", " + (e.Person == null ? "NULL" : I(e.Person.Value)) + ", '" + e.Day + "', " + (e.Amount == null ? "NULL" : I(e.Amount.Value)) + ", '" + e.State + "')"))).Append(";\n");
            return sb.ToString();
        }

        private static string I(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
