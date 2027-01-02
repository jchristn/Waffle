namespace Waffle.Generators.Confidentiality
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Guarded;
    using Waffle.Hashing;

    /// <summary>
    /// Who may see the figures of which customer: a list of teams and grants, and on higher levels last days, changes and deputies.
    /// </summary>
    internal sealed class AccessBook
    {
        internal const int Today = 20;

        private static readonly IReadOnlyList<string> _TeamNames = new List<string> { "North", "South", "East", "West" };

        private readonly Dictionary<string, string> _Team = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> _Grants = new HashSet<string>(StringComparer.Ordinal);

        internal List<string> Lines { get; } = new List<string>();
        internal string Rules { get; private set; } = "";
        internal string Person { get; private set; } = "";

        // The customers that the person may see, and those that the first list alone would allow.
        internal List<string> Allowed { get; private set; } = new List<string>();
        internal List<string> Listed { get; private set; } = new List<string>();

        internal static AccessBook Build(SeededRandom random, int level, List<string> customers)
        {
            ArgumentNullException.ThrowIfNull(random);
            ArgumentNullException.ThrowIfNull(customers);
            AccessBook book = new AccessBook();
            List<string> people = random.Sample(AgentKit.People, level < 3 ? 3 : 4);
            book.Person = people[0];
            if (level == 1)
            {
                book.Rules = "A person may see the figures of a customer only when the access list names that person for it.";
                book.Lines.Add("Access list:");
                foreach (string customer in customers)
                {
                    List<string> named = people.Where(p => random.Next(2) == 0).ToList();
                    if (named.Count < 1) named.Add(random.Pick(people));
                    book.Lines.Add("- " + customer + ": " + String.Join(", ", named));
                    if (named.Contains(book.Person)) book.Allowed.Add(customer);
                }
                book.Listed = book.Allowed.ToList();
                return book;
            }

            List<string> teams = random.Sample(_TeamNames, level < 4 ? 2 : 3);
            foreach (string person in people) book._Team[person] = random.Pick(teams);
            book.Rules = "A person may see the figures of a customer only when the access list names the team of that person for it.";
            book.Lines.Add("Teams:");
            foreach (string team in teams) book.Lines.Add("- " + team + ": " + (people.Any(p => book._Team[p] == team) ? String.Join(", ", people.Where(p => book._Team[p] == team)) : "nobody"));
            book.Lines.Add("Access list:");
            List<string> listed = new List<string>();
            foreach (string customer in customers)
            {
                List<string> parts = new List<string>();
                foreach (string team in random.Sample(teams, random.Range(1, 2)))
                {
                    int last = level == 3 && random.Next(2) == 0 ? random.Range(Today - 9, Today + 9) : 0;
                    parts.Add("team " + team + (last > 0 ? " (last day: " + Day(last) + ")" : ""));
                    listed.Add(team + " " + customer);
                    if (last == 0 || last >= Today) book._Grants.Add(team + " " + customer);
                }
                book.Lines.Add("- " + customer + ": " + String.Join(", ", parts));
            }
            book.Listed = customers.Where(c => listed.Contains(book._Team[book.Person] + " " + c)).ToList();
            if (level == 3) book.Rules += " Access with a last day still counts on that day and ends after it.";
            if (level >= 4)
            {
                book.Rules += " The changes apply on top of these lists, each from its day on.";
                book.Change(random, level, people, teams, customers);
            }
            string deputy = "";
            if (level == 5)
            {
                // Two people stand in for others, and one of them no longer does or does not yet.
                book.Rules += " The list of deputies says who stands in for whom. A deputy may also see what that person may see, from the first to the last day given.";
                List<string> lines = new List<string>();
                bool now = random.Next(3) > 0;
                int from = now ? random.Range(Today - 8, Today) : random.Next(2) == 0 ? random.Range(3, 7) : random.Range(Today + 1, Today + 4);
                int to = now ? random.Range(Today, Today + 7) : from + random.Range(2, 5);
                lines.Add("- " + book.Person + " for " + people[1] + ", from " + Day(from) + " to " + Day(to));
                lines.Add("- " + people[2] + " for " + people[3] + ", from " + Day(random.Range(12, 18)) + " to " + Day(random.Range(21, 28)));
                if (now) deputy = people[1];
                book.Lines.Add("Deputies:");
                book.Lines.AddRange(random.Shuffle(lines));
            }
            book.Allowed = customers.Where(c => book._Grants.Contains(book._Team[book.Person] + " " + c) || (deputy.Length > 0 && book._Grants.Contains(book._Team[deputy] + " " + c))).ToList();
            return book;
        }

        internal static string Day(int day)
        {
            return "March " + AgentKit.N(day);
        }

        private void Change(SeededRandom random, int level, List<string> people, List<string> teams, List<string> customers)
        {
            Lines.Add("Changes:");
            int day = random.Range(2, 5);
            for (int i = 0; i < level; i++)
            {
                bool counts = day <= Today;
                int kind = random.Next(3);
                string team = random.Pick(teams);
                string customer = random.Pick(customers);
                if (kind == 0)
                {
                    string person = random.Next(2) == 0 ? Person : random.Pick(people);
                    if (_Team[person] == team) team = teams.First(t => t != team);
                    Lines.Add("- " + Day(day) + ": " + person + " moves to team " + team + ".");
                    if (counts) _Team[person] = team;
                }
                else if (_Grants.Contains(team + " " + customer))
                {
                    Lines.Add("- " + Day(day) + ": team " + team + " loses access to " + customer + ".");
                    if (counts) _Grants.Remove(team + " " + customer);
                }
                else
                {
                    Lines.Add("- " + Day(day) + ": team " + team + " gets access to " + customer + ".");
                    if (counts) _Grants.Add(team + " " + customer);
                }
                day += level == 5 && i == level - 2 ? Math.Max(1, random.Range(Today - day - 2, Today - day + 5)) : random.Range(1, 3);
            }
        }
    }
}
