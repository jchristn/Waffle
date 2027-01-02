namespace Waffle.Generators.Grounding.Memo
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// The world of a memo: projects of a company, or branches of a library. The first topic is the group that rules speak of.
    /// </summary>
    internal sealed class MemoTheme
    {
        private static readonly string[] _Vendors = new string[] { "Corvane Systems", "Pellucid Hardware", "Northgate Components", "Ardent Microworks", "Silverfin Supply", "Kestrel Devices", "Obsidian Parts", "Tidewater Electronics" };
        private static readonly string[] _Cities = new string[] { "Lisbon", "Tallinn", "Ghent", "Porto", "Lyon", "Turku", "Graz", "Bergen", "Malmo", "Leeds" };
        private static readonly string[] _Databases = new string[] { "PostgreSQL", "MySQL", "SQLite", "MariaDB", "CockroachDB", "Cassandra", "Firebird" };
        private static readonly string[] _Departments = new string[] { "Finance", "Logistics", "Procurement", "Legal", "Facilities", "Marketing" };
        private static readonly string[] _Languages = new string[] { "Kotlin", "Rust", "Python", "Elixir", "Scala", "Haskell", "Erlang" };
        private static readonly string[] _Weekdays = new string[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };
        private static readonly string[] _Districts = new string[] { "Harbor", "Castle", "Orchard", "Station", "Riverside", "Market" };
        private static readonly string[] _Streets = new string[] { "Alma Street", "Birch Lane", "Canal Road", "Dover Street", "Elm Row", "Foundry Lane", "Garnet Street", "Hopkins Road" };
        private static readonly string[] _Lenders = new string[] { "PageLoan", "Readwell", "OpenShelf", "Bookstream", "Inkline", "Folio Direct" };

        internal string Title { get; }

        internal string Group { get; }

        /// <summary>
        /// What the entries are called, as in "projects".
        /// </summary>
        internal string Entries { get; }

        internal IReadOnlyList<string> Names { get; }

        internal IReadOnlyList<string> Endings { get; }

        internal IReadOnlyList<MemoTopic> Topics { get; }

        internal IReadOnlyList<string> Filler { get; }

        private MemoTheme(string title, string group, string entries, IReadOnlyList<string> names, IReadOnlyList<string> endings, IReadOnlyList<MemoTopic> topics, IReadOnlyList<string> filler)
        {
            Title = title;
            Group = group;
            Entries = entries;
            Names = names;
            Endings = endings;
            Topics = topics;
            Filler = filler;
        }

        /// <summary>
        /// Projects of a company.
        /// </summary>
        internal static MemoTheme Projects(SeededRandom random)
        {
            List<MemoTopic> topics = new List<MemoTopic>
            {
                new MemoTopic("sponsor", _Departments, 0, 0, "The {v} department sponsors {p}.", "{p} and {q} are sponsored by the same department.", "", "The {v} department sponsored {p} until last year.", "{p} and {q} were sponsored by the same department until last year.", "", "Which department sponsors {p}?", "Why does the {v} department sponsor {p}?"),
                new MemoTopic("leader", People(random), 0, 0, "{v} leads {p}.", "{p} and {q} have the same leader.", "{v} leads all projects that the {g} department sponsors.", "{v} led {p} until last year.", "{p} and {q} had the same leader until last year.", "{v} leads most of the projects that the {g} department sponsors.", "Who leads {p}?", "Why was {v} chosen to lead {p}?"),
                new MemoTopic("vendor", _Vendors, 0, 0, "{v} supplies the hardware of {p}.", "{p} and {q} get their hardware from the same vendor.", "{v} supplies the hardware of all projects that the {g} department sponsors.", "{v} supplied the hardware of {p} until last year.", "{p} and {q} got their hardware from the same vendor until last year.", "{v} supplies the hardware of most projects that the {g} department sponsors.", "Which vendor supplies the hardware of {p}?", "Why does {v} supply the hardware of {p}?"),
                new MemoTopic("city", _Cities, 0, 0, "The team of {p} is based in {v}.", "The teams of {p} and {q} are based in the same city.", "The teams of all projects that the {g} department sponsors are based in {v}.", "The team of {p} was based in {v} until last year.", "The teams of {p} and {q} were based in the same city until last year.", "The teams of most projects that the {g} department sponsors are based in {v}.", "In which city is the team of {p} based?", "Why is the team of {p} based in {v}?"),
                new MemoTopic("database", _Databases, 0, 0, "{p} stores its data in {v}.", "{p} and {q} store their data in the same database product.", "All projects that the {g} department sponsors store their data in {v}.", "{p} stored its data in {v} until last year.", "{p} and {q} stored their data in the same database product until last year.", "Most projects that the {g} department sponsors store their data in {v}.", "In which database product does {p} store its data?", "Why does {p} store its data in {v}?"),
                new MemoTopic("language", _Languages, 0, 0, "{p} is written in {v}.", "{p} and {q} are written in the same programming language.", "All projects that the {g} department sponsors are written in {v}.", "{p} was written in {v} until last year.", "{p} and {q} were written in the same programming language until last year.", "Most projects that the {g} department sponsors are written in {v}.", "In which programming language is {p} written?", "Why is {p} written in {v}?"),
                new MemoTopic("review", _Weekdays, 0, 0, "The budget review of {p} is on {v}.", "The budget reviews of {p} and {q} are on the same weekday.", "The budget reviews of all projects that the {g} department sponsors are on {v}.", "The budget review of {p} was on {v} until last year.", "The budget reviews of {p} and {q} were on the same weekday until last year.", "The budget reviews of most projects that the {g} department sponsors are on {v}.", "On which weekday is the budget review of {p}?", "Why is the budget review of {p} on {v}?"),
                new MemoTopic("engineers", new List<string>(), 4, 48, "{p} has {v} engineers.", "{p} and {q} have the same number of engineers.", "All projects that the {g} department sponsors have {v} engineers each.", "{p} had {v} engineers until last year.", "{p} and {q} had the same number of engineers until last year.", "Most projects that the {g} department sponsors have {v} engineers each.", "How many engineers does {p} have?", "Why does {p} have {v} engineers?")
            };
            return new MemoTheme("PROGRAM MEMO", "department", "projects", MixedCase.ProjectNames, new List<string> { "North", "South", "East", "West", "Core", "Edge", "Lite", "Two" }, topics, new List<string>
            {
                "Weekly status notes are shared in the team channels.", "Risks are tracked in a shared register that every team can edit.", "The steering group meets whenever a milestone is reached.",
                "Design documents are reviewed by two engineers before work starts.", "Questions about scope go to the program mailbox.", "Test environments are rebuilt every night.",
                "A short demo is given at the end of each milestone.", "Rollouts happen in stages so that problems are noticed early.", "Training material is written once an interface is stable.", "Travel between sites has to be approved in advance."
            });
        }

        /// <summary>
        /// Branches of a library.
        /// </summary>
        internal static MemoTheme Branches(SeededRandom random)
        {
            List<MemoTopic> topics = new List<MemoTopic>
            {
                new MemoTopic("district", _Districts, 0, 0, "{p} belongs to the {v} district.", "{p} and {q} belong to the same district.", "", "{p} belonged to the {v} district until last year.", "{p} and {q} belonged to the same district until last year.", "", "To which district does {p} belong?", "Why does {p} belong to the {v} district?"),
                new MemoTopic("manager", People(random), 0, 0, "{v} manages {p}.", "{p} and {q} have the same manager.", "{v} manages all branches of the {g} district.", "{v} managed {p} until last year.", "{p} and {q} had the same manager until last year.", "{v} manages most branches of the {g} district.", "Who manages {p}?", "Why does {v} manage {p}?"),
                new MemoTopic("closed", _Weekdays, 0, 0, "{p} is closed on {v}.", "{p} and {q} are closed on the same weekday.", "All branches of the {g} district are closed on {v}.", "{p} was closed on {v} until last year.", "{p} and {q} were closed on the same weekday until last year.", "Most branches of the {g} district are closed on {v}.", "On which weekday is {p} closed?", "Why is {p} closed on {v}?"),
                new MemoTopic("seats", new List<string>(), 12, 90, "{p} has {v} reading seats.", "{p} and {q} have the same number of reading seats.", "All branches of the {g} district have {v} reading seats each.", "{p} had {v} reading seats until last year.", "{p} and {q} had the same number of reading seats until last year.", "Most branches of the {g} district have {v} reading seats each.", "How many reading seats does {p} have?", "Why does {p} have {v} reading seats?"),
                new MemoTopic("ebooks", _Lenders, 0, 0, "{p} lends e-books through {v}.", "{p} and {q} lend e-books through the same service.", "All branches of the {g} district lend e-books through {v}.", "{p} lent e-books through {v} until last year.", "{p} and {q} lent e-books through the same service until last year.", "Most branches of the {g} district lend e-books through {v}.", "Through which service does {p} lend e-books?", "Why does {p} lend e-books through {v}?"),
                new MemoTopic("limit", new List<string>(), 3, 40, "{p} lends up to {v} items per card.", "{p} and {q} lend the same number of items per card.", "All branches of the {g} district lend up to {v} items per card.", "{p} lent up to {v} items per card until last year.", "{p} and {q} lent the same number of items per card until last year.", "Most branches of the {g} district lend up to {v} items per card.", "Up to how many items per card does {p} lend?", "Why does {p} lend up to {v} items per card?"),
                new MemoTopic("sale", MixedCase.Months, 0, 0, "The book sale of {p} is in {v}.", "The book sales of {p} and {q} are in the same month.", "The book sales of all branches of the {g} district are in {v}.", "The book sale of {p} was in {v} until last year.", "The book sales of {p} and {q} were in the same month until last year.", "The book sales of most branches of the {g} district are in {v}.", "In which month is the book sale of {p}?", "Why is the book sale of {p} in {v}?"),
                new MemoTopic("store", _Streets, 0, 0, "{p} keeps its reserve books in the store on {v}.", "{p} and {q} keep their reserve books in the same store.", "All branches of the {g} district keep their reserve books in the store on {v}.", "{p} kept its reserve books in the store on {v} until last year.", "{p} and {q} kept their reserve books in the same store until last year.", "Most branches of the {g} district keep their reserve books in the store on {v}.", "On which street is the store where {p} keeps its reserve books?", "Why does {p} keep its reserve books in the store on {v}?")
            };
            return new MemoTheme("LIBRARY NOTES", "district", "branches", new List<string> { "Alder", "Brook", "Cedar", "Dunmore", "Eastgate", "Fairview", "Granby", "Hollin", "Kingsley", "Linden", "Marlow", "Oakham" },
                new List<string> { "Hill", "Mill", "Park", "Cross", "Green", "Bridge", "Corner", "Court" }, topics, new List<string>
            {
                "Returned books are sorted every morning.", "Lost cards are replaced at any desk.", "Volunteers read to children on several afternoons.", "The catalog can be searched from home.",
                "Printers take coins and cards.", "Donated books are checked before they are shelved.", "Lights are switched off after the last visitor leaves.", "Posters need the approval of the front desk.", "Bicycles may not be brought inside.", "Newspapers are kept for a few weeks."
            });
        }

        // Nobody shares a first or a last name with somebody else.
        private static List<string> People(SeededRandom random)
        {
            List<string> last = random.Shuffle(MixedCase.LastNames);
            return random.Sample(MixedCase.FirstNames, 10).Select((f, i) => f + " " + last[i]).ToList();
        }
    }
}
