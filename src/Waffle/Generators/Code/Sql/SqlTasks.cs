namespace Waffle.Generators.Code.Sql
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// The questions of the code.sql tests by level: one table, a join with groups, people without a match, missing values
    /// and the best row of each group, and sums that run, averages of sums and gaps between rows.
    /// </summary>
    internal static class SqlTasks
    {
        internal const int PerLevel = 3;

        internal static SqlTask Build(SeededRandom random, SqlTheme theme, int level, int family)
        {
            switch (level)
            {
                case 1: return family == 0 ? Filter(random, theme) : family == 1 ? States(random, theme) : Days(theme);
                case 2: return family == 0 ? Sums(theme) : family == 1 ? DifferentDays(theme) : Cities(theme);
                case 3: return family == 0 ? Everybody(theme) : family == 1 ? FanOut(theme) : AtLeast(random, theme);
                case 4: return family == 0 ? Never(theme) : family == 1 ? Latest(theme) : Shares(theme);
                default: return family == 0 ? Running(theme) : family == 1 ? AboveAverage(theme) : Gaps(theme);
            }
        }

        private static object?[] Row(params object?[] values)
        {
            return values.Select(v => v is int i ? (object?)(long)i : v).ToArray();
        }

        private static SqlTask Filter(SeededRandom random, SqlTheme t)
        {
            string least = (random.Range(4, 7) * 5).ToString(CultureInfo.InvariantCulture);
            int n = Int32.Parse(least, CultureInfo.InvariantCulture);
            const string select = "SELECT id, {amount}\nFROM {events}\nWHERE state = '{done}' AND {amount} ";
            return new SqlTask(t, "filter", "Every {event} with the state '{done}' whose {amount} is at least " + least + ".", "the id of the {event}, its {amount}", "{amount}, the highest first, and rows with the same {amount} by id, the lowest first",
                select + ">= " + least + "\nORDER BY {amount} DESC, id",
                new List<SqlSlip> { new SqlSlip(select + "> " + least + "\nORDER BY {amount} DESC, id"), new SqlSlip("SELECT id, {amount}\nFROM {events}\nWHERE {amount} >= " + least + "\nORDER BY {amount} DESC, id"), new SqlSlip(select + ">= " + least + "\nORDER BY {amount} DESC, id DESC", true) },
                (d, s) =>
                {
                    List<SqlEvent> found = d.Events.Where(e => (s == 1 || e.State == t.Done) && (s == 0 ? e.Amount > n : e.Amount >= n)).ToList();
                    return found.OrderByDescending(e => e.Amount).ThenBy(e => s == 2 ? -e.Id : e.Id).Select(e => Row(e.Id, e.Amount)).ToList();
                });
        }

        private static SqlTask States(SeededRandom random, SqlTheme t)
        {
            return new SqlTask(t, "states", "For every state that occurs: how many {events} have it, and for how many of these the {amount} is known.", "the state, the number of {events}, the number of {events} whose {amount} is known", "state",
                "SELECT state, COUNT(*), COUNT({amount})\nFROM {events}\nGROUP BY state\nORDER BY state",
                new List<SqlSlip> { new SqlSlip("SELECT state, COUNT(*), COUNT(*)\nFROM {events}\nGROUP BY state\nORDER BY state"), new SqlSlip("SELECT state, COUNT(*), COUNT({amount})\nFROM {events}\nWHERE {amount} IS NOT NULL\nGROUP BY state\nORDER BY state"), new SqlSlip("SELECT state, COUNT(*), COUNT(DISTINCT {amount})\nFROM {events}\nGROUP BY state\nORDER BY state") },
                (d, s) => d.Events.Where(e => s != 1 || e.Amount != null).GroupBy(e => e.State, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal)
                    .Select(g => Row(g.Key, g.Count(), s == 0 ? g.Count() : s == 2 ? g.Where(e => e.Amount != null).Select(e => e.Amount).Distinct().Count() : g.Count(e => e.Amount != null))).ToList()) { NoAmount = true };
        }

        private static SqlTask Days(SqlTheme t)
        {
            return new SqlTask(t, "days", "For every day with more than one {event}: how many {events} there were and the highest {amount} among them.", "the day, the number of {events}, the highest {amount}", "day, the latest first",
                "SELECT day, COUNT(*), MAX({amount})\nFROM {events}\nGROUP BY day\nHAVING COUNT(*) > 1\nORDER BY day DESC",
                new List<SqlSlip> { new SqlSlip("SELECT day, COUNT(*), MAX({amount})\nFROM {events}\nGROUP BY day\nORDER BY day DESC"), new SqlSlip("SELECT day, COUNT(*), MAX({amount})\nFROM {events}\nWHERE state = '{done}'\nGROUP BY day\nHAVING COUNT(*) > 1\nORDER BY day DESC"), new SqlSlip("SELECT day, COUNT(*), MAX({amount})\nFROM {events}\nGROUP BY day\nHAVING COUNT(*) > 1\nORDER BY day", true) },
                (d, s) =>
                {
                    List<object?[]> rows = d.Events.Where(e => s != 1 || e.State == t.Done).GroupBy(e => e.Day, StringComparer.Ordinal).Where(g => s == 0 || g.Count() > 1).OrderByDescending(g => g.Key, StringComparer.Ordinal).Select(g => Row(g.Key, g.Count(), g.Max(e => e.Amount))).ToList();
                    if (s == 2) rows.Reverse();
                    return rows;
                });
        }

        private static SqlTask Sums(SqlTheme t)
        {
            const string head = "SELECT p.name, SUM(e.{amount}) AS amount\nFROM {people} p\nJOIN {events} e ON e.{key} = p.id\n";
            const string tail = "GROUP BY p.id, p.name\nORDER BY amount DESC, p.name";
            return new SqlTask(t, "sums", "Every {person} who has at least one {event} with the state '{done}', with the sum of {amount} over these {events}.", "the name, the sum", "the sum, the highest first, and equal sums by name",
                head + "WHERE e.state = '{done}'\n" + tail,
                new List<SqlSlip> { new SqlSlip(head + tail), new SqlSlip(head + "WHERE e.state = '{done}'\nGROUP BY p.id, p.name\nORDER BY p.name", true), new SqlSlip(head + "WHERE e.state <> '{lost}'\n" + tail) },
                (d, s) =>
                {
                    List<object?[]> rows = d.People.Where(p => d.Events.Any(e => e.Person == p.Id && Counts(e))).Select(p => Row(p.Name, d.Events.Where(e => e.Person == p.Id && Counts(e)).Sum(e => e.Amount!.Value))).ToList();
                    return (s == 1 ? rows.OrderBy(r => (string)r[0]!, StringComparer.Ordinal) : rows.OrderByDescending(r => (long)r[1]!).ThenBy(r => (string)r[0]!, StringComparer.Ordinal)).ToList();
                    bool Counts(SqlEvent e)
                    {
                        return s == 0 || (s == 2 ? e.State != t.Lost : e.State == t.Done);
                    }
                });
        }

        private static SqlTask DifferentDays(SqlTheme t)
        {
            const string rest = "\nFROM {events} e\nJOIN {people} p ON p.id = e.{key}\nGROUP BY p.id, p.name\nORDER BY p.name";
            return new SqlTask(t, "different-days", "Every {person} who has at least one {event}, with the number of different days on which the {person} had one.", "the name, the number of days", "name",
                "SELECT p.name, COUNT(DISTINCT e.day)" + rest,
                new List<SqlSlip> { new SqlSlip("SELECT p.name, COUNT(e.day)" + rest), new SqlSlip("SELECT p.name, COUNT(DISTINCT e.state)" + rest), new SqlSlip("SELECT p.name, COUNT(DISTINCT e.day)\nFROM {events} e\nJOIN {people} p ON p.id = e.{key}\nWHERE e.state = '{done}'\nGROUP BY p.id, p.name\nORDER BY p.name") },
                (d, s) => d.People.OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => new KeyValuePair<string, List<SqlEvent>>(p.Name, d.Events.Where(e => e.Person == p.Id && (s != 2 || e.State == t.Done)).ToList())).Where(p => p.Value.Count > 0)
                    .Select(p => Row(p.Key, s == 0 ? p.Value.Count : p.Value.Select(e => s == 1 ? e.State : e.Day).Distinct(StringComparer.Ordinal).Count())).ToList());
        }

        private static SqlTask Cities(SqlTheme t)
        {
            const string from = "FROM {people} p\nJOIN {events} e ON e.{key} = p.id\n";
            return new SqlTask(t, "cities", "Every city whose {people} together have at least two {events} with the state '{done}', with the number of these {events} and the highest {amount} among them.", "the city, the number of {events}, the highest {amount}", "city",
                "SELECT p.city, COUNT(*), MAX(e.{amount})\n" + from + "WHERE e.state = '{done}'\nGROUP BY p.city\nHAVING COUNT(*) >= 2\nORDER BY p.city",
                new List<SqlSlip> { new SqlSlip("SELECT p.city, COUNT(*), MAX(e.{amount})\n" + from + "WHERE e.state = '{done}'\nGROUP BY p.city\nORDER BY p.city"), new SqlSlip("SELECT p.city, COUNT(*), MAX(e.{amount})\n" + from + "GROUP BY p.city\nHAVING COUNT(*) >= 2\nORDER BY p.city"), new SqlSlip("SELECT p.city, COUNT(*), MAX(e.{amount})\n" + from + "WHERE e.state = '{done}'\nGROUP BY p.id, p.city\nHAVING COUNT(*) >= 2\nORDER BY p.city", false, false) },
                (d, s) =>
                {
                    List<SqlEvent> counted = d.Events.Where(e => s == 1 || e.State == t.Done).ToList();
                    return d.People.GroupBy(p => s == 2 ? p.City + "/" + p.Id : p.City!, StringComparer.Ordinal)
                        .Select(g => new KeyValuePair<string, List<SqlEvent>>(g.First().City!, counted.Where(e => g.Any(p => p.Id == e.Person)).ToList())).Where(g => g.Value.Count >= (s == 0 ? 1 : 2))
                        .OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => Row(g.Key, g.Value.Count, g.Value.Max(e => e.Amount))).ToList();
                });
        }

        private static SqlTask Everybody(SqlTheme t)
        {
            const string tail = "GROUP BY p.id, p.name\nORDER BY n DESC, p.name";
            return new SqlTask(t, "everybody", "Every {person}, also one without any {event}, with the number of {events} of the {person} that have the state '{open}'.", "the name, the number", "the number, the highest first, and equal numbers by name",
                "SELECT p.name, COUNT(e.id) AS n\nFROM {people} p\nLEFT JOIN {events} e ON e.{key} = p.id AND e.state = '{open}'\n" + tail,
                new List<SqlSlip> { new SqlSlip("SELECT p.name, COUNT(e.id) AS n\nFROM {people} p\nLEFT JOIN {events} e ON e.{key} = p.id\nWHERE e.state = '{open}'\n" + tail), new SqlSlip("SELECT p.name, COUNT(*) AS n\nFROM {people} p\nLEFT JOIN {events} e ON e.{key} = p.id AND e.state = '{open}'\n" + tail), new SqlSlip("SELECT p.name, COUNT(e.id) AS n\nFROM {people} p\nLEFT JOIN {events} e ON e.{key} = p.id\n" + tail) },
                (d, s) => d.People.Select(p => new KeyValuePair<string, int>(p.Name, d.Events.Count(e => e.Person == p.Id && (s == 2 || e.State == t.Open)))).Where(p => s != 0 || p.Value > 0)
                    .Select(p => Row(p.Key, s == 1 ? Math.Max(1, p.Value) : p.Value)).OrderByDescending(r => (long)r[1]!).ThenBy(r => (string)r[0]!, StringComparer.Ordinal).ToList());
        }

        private static SqlTask FanOut(SqlTheme t)
        {
            const string from = "\nFROM {people} p\nLEFT JOIN {events} e ON e.{key} = p.id\n";
            return new SqlTask(t, "fan-out", "Every known city, with the number of {people} who live there and the number of {events} that these {people} have together. A city whose {people} have no {event} is listed with 0. {People} without a known city are left out.", "the city, the number of {people}, the number of {events}", "city",
                "SELECT p.city, COUNT(DISTINCT p.id), COUNT(e.id)" + from + "WHERE p.city IS NOT NULL\nGROUP BY p.city\nORDER BY p.city",
                new List<SqlSlip> { new SqlSlip("SELECT p.city, COUNT(p.id), COUNT(e.id)" + from + "WHERE p.city IS NOT NULL\nGROUP BY p.city\nORDER BY p.city"), new SqlSlip("SELECT p.city, COUNT(DISTINCT p.id), COUNT(*)" + from + "WHERE p.city IS NOT NULL\nGROUP BY p.city\nORDER BY p.city"), new SqlSlip("SELECT p.city, COUNT(DISTINCT p.id), COUNT(e.id)\nFROM {people} p\nJOIN {events} e ON e.{key} = p.id\nWHERE p.city IS NOT NULL\nGROUP BY p.city\nORDER BY p.city") },
                (d, s) => d.People.Where(p => p.City != null).GroupBy(p => p.City!, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g =>
                {
                    List<int> each = g.Select(p => d.Events.Count(e => e.Person == p.Id)).ToList();
                    int padded = each.Sum(n => Math.Max(1, n));
                    return Row(g.Key, s == 0 ? padded : s == 2 ? each.Count(n => n > 0) : each.Count, s == 1 ? padded : each.Sum());
                }).Where(r => s != 2 || (long)r[1]! > 0).ToList()) { NoCity = true };
        }

        private static SqlTask AtLeast(SeededRandom random, SqlTheme t)
        {
            int limit = random.Range(6, 9) * 10;
            string n = limit.ToString(CultureInfo.InvariantCulture);
            string tail = "GROUP BY p.id, p.name\nHAVING COALESCE(SUM(e.{amount}), 0) < " + n + "\nORDER BY p.name";
            return new SqlTask(t, "below", "Every {person} whose {events} with the state '{done}' have a sum of {amount} below " + n + ". For a {person} without a matching {event} the sum is 0, so this {person} is listed too.", "the name, the sum", "name",
                "SELECT p.name, COALESCE(SUM(e.{amount}), 0)\nFROM {people} p\nLEFT JOIN {events} e ON e.{key} = p.id AND e.state = '{done}'\n" + tail,
                new List<SqlSlip> { new SqlSlip("SELECT p.name, SUM(e.{amount})\nFROM {people} p\nJOIN {events} e ON e.{key} = p.id AND e.state = '{done}'\nGROUP BY p.id, p.name\nHAVING SUM(e.{amount}) < " + n + "\nORDER BY p.name"), new SqlSlip("SELECT p.name, SUM(e.{amount})\nFROM {people} p\nLEFT JOIN {events} e ON e.{key} = p.id AND e.state = '{done}'\nWHERE e.{amount} < " + n + " OR e.id IS NULL\nGROUP BY p.id, p.name\nORDER BY p.name"), new SqlSlip("SELECT p.name, COALESCE(SUM(e.{amount}), 0)\nFROM {people} p\nLEFT JOIN {events} e ON e.{key} = p.id\n" + tail) },
                (d, s) => d.People.OrderBy(p => p.Name, StringComparer.Ordinal).Select(p =>
                {
                    List<SqlEvent> own = d.Events.Where(e => e.Person == p.Id && (s == 2 || e.State == t.Done)).ToList();
                    return own.Count < 1 ? Row(p.Name, s == 0 ? -1 : s == 1 ? null : 0) : Row(p.Name, own.Sum(e => e.Amount!.Value));
                }).Where(r => s == 1 || (r[1] is long sum && sum < limit && sum >= 0)).ToList());
        }

        private static SqlTask Never(SqlTheme t)
        {
            return new SqlTask(t, "never", "Every {person} who has no {event} with the state '{lost}'. A {person} without any {event} belongs to the result.", "the name, the city", "name",
                "SELECT p.name, p.city\nFROM {people} p\nWHERE NOT EXISTS (SELECT 1 FROM {events} e WHERE e.{key} = p.id AND e.state = '{lost}')\nORDER BY p.name",
                new List<SqlSlip> { new SqlSlip("SELECT p.name, p.city\nFROM {people} p\nWHERE p.id NOT IN (SELECT {key} FROM {events} WHERE state = '{lost}')\nORDER BY p.name"), new SqlSlip("SELECT DISTINCT p.name, p.city\nFROM {people} p\nJOIN {events} e ON e.{key} = p.id\nWHERE e.state <> '{lost}'\nORDER BY p.name"), new SqlSlip("SELECT p.name, p.city\nFROM {people} p\nLEFT JOIN {events} e ON e.{key} = p.id\nWHERE e.state IS NULL OR e.state <> '{lost}'\nGROUP BY p.id, p.name, p.city\nORDER BY p.name") },
                (d, s) => d.People.OrderBy(p => p.Name, StringComparer.Ordinal).Where(p =>
                {
                    List<SqlEvent> own = d.Events.Where(e => e.Person == p.Id).ToList();
                    bool other = own.Any(e => e.State != t.Lost);
                    if (s == 0 && d.Events.Any(e => e.Person == null && e.State == t.Lost)) return false;
                    return s == 1 ? other : s == 2 ? other || own.Count < 1 : own.All(e => e.State != t.Lost);
                }).Select(p => Row(p.Name, p.City)).ToList()) { NoPerson = true };
        }

        private static SqlTask Latest(SqlTheme t)
        {
            const string numbered = "SELECT name, day, {amount}\nFROM (\n  SELECT p.name, e.day, e.{amount}, ROW_NUMBER() OVER (PARTITION BY p.id ORDER BY ";
            const string end = ") AS r\n  FROM {people} p\n  JOIN {events} e ON e.{key} = p.id\n) ranked\nWHERE r = 1\nORDER BY name";
            return new SqlTask(t, "latest", "For every {person} who has at least one {event}, the latest {event}. When a {person} has several {events} on the latest day, take the one with the highest id.", "the name, the day and the {amount} of this {event}", "name",
                numbered + "e.day DESC, e.id DESC" + end,
                new List<SqlSlip> { new SqlSlip(numbered + "e.id DESC" + end), new SqlSlip(numbered + "e.day DESC, e.id" + end), new SqlSlip("SELECT p.name, MAX(e.day), MAX(e.{amount})\nFROM {people} p\nJOIN {events} e ON e.{key} = p.id\nGROUP BY p.id, p.name\nORDER BY p.name") },
                (d, s) => d.People.OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => new KeyValuePair<string, List<SqlEvent>>(p.Name, d.Events.Where(e => e.Person == p.Id).ToList())).Where(p => p.Value.Count > 0).Select(p =>
                {
                    if (s == 2) return Row(p.Key, p.Value.Max(e => e.Day), p.Value.Max(e => e.Amount));
                    SqlEvent last = s == 0 ? p.Value.OrderByDescending(e => e.Id).First() : p.Value.OrderByDescending(e => e.Date).ThenBy(e => s == 1 ? e.Id : -e.Id).First();
                    return Row(p.Key, last.Day, last.Amount);
                }).ToList());
        }

        private static SqlTask Shares(SqlTheme t)
        {
            const string from = "\nFROM {events} e\nLEFT JOIN {people} p ON p.id = e.{key}\nWHERE e.{amount} ";
            return new SqlTask(t, "unmatched", "Every {event} whose {amount} is not known or whose {person} is not entered.", "the id of the {event}, the name of the {person} or the text 'nobody' when none is entered, the {amount} or 0 when it is not known", "the id of the {event}",
                "SELECT e.id, COALESCE(p.name, 'nobody'), COALESCE(e.{amount}, 0)" + from + "IS NULL OR e.{key} IS NULL\nORDER BY e.id",
                new List<SqlSlip> { new SqlSlip("SELECT e.id, COALESCE(p.name, 'nobody'), COALESCE(e.{amount}, 0)" + from + "= NULL OR e.{key} IS NULL\nORDER BY e.id"), new SqlSlip("SELECT e.id, COALESCE(p.name, 'nobody'), COALESCE(e.{amount}, 0)\nFROM {events} e\nJOIN {people} p ON p.id = e.{key}\nWHERE e.{amount} IS NULL OR e.{key} IS NULL\nORDER BY e.id"), new SqlSlip("SELECT e.id, COALESCE(p.name, 'nobody'), COALESCE(e.{amount}, 0)" + from + "IS NULL AND e.{key} IS NULL\nORDER BY e.id") },
                (d, s) => d.Events.Where(e =>
                {
                    bool amount = e.Amount == null;
                    bool person = e.Person == null;
                    return s == 0 ? person : s == 1 ? amount && !person : s == 2 ? amount && person : amount || person;
                }).OrderBy(e => e.Id).Select(e => Row(e.Id, d.NameOf(e) ?? "nobody", e.Amount ?? 0)).ToList()) { NoPerson = true, NoAmount = true };
        }

        private static SqlTask Running(SqlTheme t)
        {
            const string from = "\nFROM {people} p\nJOIN {events} e ON e.{key} = p.id\n";
            const string end = "ORDER BY p.name, e.day, e.id";
            return new SqlTask(t, "running", "Every {event} with the state '{done}', with the running sum of {amount} of its {person}: the sum over this {event} and all earlier {events} of the same {person} with the state '{done}'. Of two {events} on one day, the one with the lower id is the earlier one. Where the {amount} is not known, it counts as 0.", "the name of the {person}, the id of the {event}, the running sum", "name, then day, then id",
                "SELECT p.name, e.id, SUM(COALESCE(e.{amount}, 0)) OVER (PARTITION BY p.id ORDER BY e.day, e.id)" + from + "WHERE e.state = '{done}'\n" + end,
                new List<SqlSlip> { new SqlSlip("SELECT p.name, e.id, SUM(COALESCE(e.{amount}, 0)) OVER (PARTITION BY p.id ORDER BY e.day)" + from + "WHERE e.state = '{done}'\n" + end), new SqlSlip("SELECT p.name, e.id, SUM(COALESCE(e.{amount}, 0)) OVER (ORDER BY p.name, e.day, e.id)" + from + "WHERE e.state = '{done}'\n" + end), new SqlSlip("SELECT p.name, e.id, SUM(COALESCE(e.{amount}, 0)) OVER (PARTITION BY p.id ORDER BY e.id)" + from + "WHERE e.state = '{done}'\n" + end) },
                (d, s) =>
                {
                    List<SqlEvent> done = d.Events.Where(e => e.State == t.Done).OrderBy(e => d.NameOf(e), StringComparer.Ordinal).ThenBy(e => e.Date).ThenBy(e => e.Id).ToList();
                    return done.Select((e, i) => Row(d.NameOf(e), e.Id, s == 1 ? done.Take(i + 1).Sum(x => x.Amount ?? 0) : done.Where((x, j) => x.Person == e.Person && (s == 0 ? x.Date <= e.Date : s == 2 ? x.Id <= e.Id : j <= i)).Sum(x => x.Amount ?? 0))).ToList();
                }) { NoAmount = true };
        }

        private static SqlTask AboveAverage(SqlTheme t)
        {
            const string with = "WITH sums AS (\n  SELECT p.name, SUM(e.{amount}) AS amount\n  FROM {people} p\n  JOIN {events} e ON e.{key} = p.id\n  WHERE e.state = '{done}'\n  GROUP BY p.id, p.name\n)\nSELECT name, amount\nFROM sums\nWHERE amount > ";
            const string end = "\nORDER BY name";
            return new SqlTask(t, "above-average", "Add up the {amount} of the {events} with the state '{done}' for each {person} who has such {events}. Return every {person} whose sum is higher than the average of these sums. {People} without such {events} do not count in the average.", "the name, the sum", "name",
                with + "(SELECT AVG(amount) FROM sums)" + end,
                new List<SqlSlip> { new SqlSlip(with + "(SELECT AVG({amount}) FROM {events} WHERE state = '{done}')" + end), new SqlSlip(with + "(SELECT 1.0 * SUM(amount) / (SELECT COUNT(*) FROM {people}) FROM sums)" + end), new SqlSlip("SELECT p.name, SUM(e.{amount})\nFROM {people} p\nJOIN {events} e ON e.{key} = p.id\nWHERE e.state = '{done}' AND e.{amount} > (SELECT AVG({amount}) FROM {events} WHERE state = '{done}')\nGROUP BY p.id, p.name\nORDER BY p.name") },
                (d, s) =>
                {
                    List<SqlEvent> done = d.Events.Where(e => e.State == t.Done).ToList();
                    long all = done.Sum(e => (long)e.Amount!.Value);
                    if (s == 2) return done.Where(e => e.Amount!.Value * done.Count > all).GroupBy(e => d.NameOf(e)!, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => Row(g.Key, g.Sum(e => e.Amount!.Value))).ToList();
                    List<IGrouping<string, SqlEvent>> each = done.GroupBy(e => d.NameOf(e)!, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
                    long by = s == 0 ? done.Count : s == 1 ? d.People.Count : each.Count;
                    return each.Where(g => g.Sum(e => (long)e.Amount!.Value) * by > all).Select(g => Row(g.Key, g.Sum(e => e.Amount!.Value))).ToList();
                });
        }

        private static SqlTask Gaps(SqlTheme t)
        {
            const string gap = "CAST(JULIANDAY(day) - JULIANDAY(LAG(day) OVER (PARTITION BY {key} ORDER BY day, id)) AS INTEGER) AS days\n  FROM {events}\n";
            const string select = "SELECT p.name, MAX(g.days)\nFROM {people} p\nJOIN (\n  SELECT {key}, ";
            const string end = ") g ON g.{key} = p.id\nWHERE g.days IS NOT NULL\nGROUP BY p.id, p.name\nORDER BY p.name";
            return new SqlTask(t, "gaps", "Every {person} who has at least two {events} that do not have the state '{lost}', with the longest gap between two such {events} that follow each other in time. The gap is the number of days from one day to the next: 2026-03-01 to 2026-03-04 is 3, and two {events} on the same day have a gap of 0.", "the name, the longest gap in days", "name",
                select + gap + "  WHERE state <> '{lost}'\n" + end,
                new List<SqlSlip> { new SqlSlip(select + gap + end), new SqlSlip("SELECT p.name, CAST(JULIANDAY(MAX(e.day)) - JULIANDAY(MIN(e.day)) AS INTEGER)\nFROM {people} p\nJOIN {events} e ON e.{key} = p.id\nWHERE e.state <> '{lost}'\nGROUP BY p.id, p.name\nHAVING COUNT(*) > 1\nORDER BY p.name"), new SqlSlip((select + gap).Replace("ORDER BY day, id", "ORDER BY id", StringComparison.Ordinal) + "  WHERE state <> '{lost}'\n" + end) },
                (d, s) => d.People.OrderBy(p => p.Name, StringComparer.Ordinal).Select(p =>
                {
                    List<SqlEvent> own = d.Events.Where(e => e.Person == p.Id && (s == 0 || e.State != t.Lost)).OrderBy(e => s == 2 ? 0 : e.Date.DayOfYear).ThenBy(e => e.Id).ToList();
                    if (own.Count < 2) return Row(p.Name, null);
                    return Row(p.Name, s == 1 ? (own[^1].Date - own[0].Date).Days : own.Skip(1).Select((e, i) => (e.Date - own[i].Date).Days).Max());
                }).Where(r => r[1] != null).ToList());
        }
    }
}
