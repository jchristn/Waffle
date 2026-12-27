namespace Waffle.Generators.Grounding
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// A generated project memo: a handful of facts mixed with filler, and the facts it leaves out.
    /// </summary>
    public class ProjectMemo
    {
        private string _Project = "";
        private string _Text = "";
        private List<MemoFact> _Present = new List<MemoFact>();
        private List<MemoFact> _Absent = new List<MemoFact>();

        private static readonly IReadOnlyList<string> _Vendors = new List<string> { "Corvane Systems", "Pellucid Hardware", "Northgate Components", "Ardent Microworks", "Silverfin Supply", "Kestrel Devices" };
        private static readonly IReadOnlyList<string> _Cities = new List<string> { "Lisbon", "Tallinn", "Ghent", "Porto", "Lyon", "Turku", "Graz", "Bergen" };
        private static readonly IReadOnlyList<string> _Databases = new List<string> { "PostgreSQL", "MySQL", "SQLite", "MariaDB", "CockroachDB" };
        private static readonly IReadOnlyList<string> _Departments = new List<string> { "Finance", "Logistics", "Customer Support", "Procurement", "Legal", "Facilities" };
        private static readonly IReadOnlyList<string> _Languages = new List<string> { "Kotlin", "Rust", "Go", "Python", "Elixir", "Scala" };
        private static readonly IReadOnlyList<string> _Weekdays = new List<string> { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday" };

        private static readonly IReadOnlyList<string> _Filler = new List<string>
        {
            "The {p} project replaces a system that has been in service for a long time.",
            "Weekly status notes are shared in the team channel.",
            "Risks are tracked in a shared register that anyone on the team can edit.",
            "The steering group meets whenever a milestone is reached.",
            "Design documents are reviewed by at least two engineers before work starts.",
            "The first phase covers read-only reporting; write access follows later.",
            "Questions about scope should go to the project mailbox.",
            "Test environments are rebuilt from scratch every night.",
            "A short demo is given at the end of each milestone.",
            "The rollout will happen in stages so that problems can be caught early.",
            "Existing reports keep working during the transition.",
            "Training material for users will be written once the interface is stable."
        };

        /// <summary>
        /// Project name.
        /// </summary>
        public string Project
        {
            get { return _Project; }
            set { _Project = value ?? ""; }
        }

        /// <summary>
        /// Memo text.
        /// </summary>
        public string Text
        {
            get { return _Text; }
            set { _Text = value ?? ""; }
        }

        /// <summary>
        /// Facts stated in the memo.
        /// </summary>
        public List<MemoFact> Present
        {
            get { return _Present; }
            set { _Present = value ?? new List<MemoFact>(); }
        }

        /// <summary>
        /// Facts the memo does not state.
        /// </summary>
        public List<MemoFact> Absent
        {
            get { return _Absent; }
            set { _Absent = value ?? new List<MemoFact>(); }
        }

        /// <summary>
        /// Generate a memo.
        /// </summary>
        /// <param name="random">Seeded random.</param>
        /// <returns>Memo.</returns>
        public static ProjectMemo Create(SeededRandom random)
        {
            ArgumentNullException.ThrowIfNull(random);
            ProjectMemo memo = new ProjectMemo();
            memo.Project = random.Pick(MixedCase.ProjectNames);
            List<MemoFact> all = AllFacts(random);
            List<MemoFact> shuffled = random.Shuffle(all);
            memo.Present = shuffled.Take(6).ToList();
            memo.Absent = shuffled.Skip(6).ToList();

            List<string> sentences = new List<string>();
            foreach (MemoFact f in memo.Present) sentences.Add(f.Sentence);
            foreach (string s in random.Sample(_Filler, 5)) sentences.Add(s.Replace("{p}", memo.Project, StringComparison.Ordinal));
            sentences = random.Shuffle(sentences);

            StringBuilder sb = new StringBuilder();
            sb.Append("PROJECT MEMO: ").Append(memo.Project).Append("\n\n");
            for (int i = 0; i < sentences.Count; i++)
            {
                sb.Append(sentences[i]);
                sb.Append(i % 4 == 3 ? "\n\n" : " ");
            }
            memo.Text = sb.ToString().TrimEnd();
            return memo;
        }

        private static List<MemoFact> AllFacts(SeededRandom r)
        {
            List<MemoFact> ret = new List<MemoFact>();
            string owner = r.Pick(MixedCase.FirstNames) + " " + r.Pick(MixedCase.LastNames);
            string otherOwner = Other(r, MixedCase.FirstNames, owner.Split(' ')[0]) + " " + r.Pick(MixedCase.LastNames);
            ret.Add(Fact("owner", "Who leads the project?", "who leads the project", owner, otherOwner, "The project is led by {v}."));
            ret.Add(Fact("vendor", "Which vendor supplies the hardware?", "which vendor supplies the hardware", r.Pick(_Vendors), "", "Hardware is supplied by {v}."));
            ret.Add(Fact("city", "In which city is the project team based?", "where the team is based", r.Pick(_Cities), "", "The team is based in {v}."));
            ret.Add(Fact("database", "Which database will the new system use?", "which database the new system will use", r.Pick(_Databases), "", "The new system will store its data in {v}."));
            int team = r.Range(4, 19);
            ret.Add(Fact("team", "How many engineers are on the team?", "how many engineers are on the team", Num(team), Num(team + r.Range(2, 6)), "There are {v} engineers on the team."));
            int servers = r.Range(12, 80);
            ret.Add(Fact("servers", "How many servers will be decommissioned?", "how many servers will be decommissioned", Num(servers), Num(servers + r.Range(5, 20)), "The plan decommissions {v} servers."));
            ret.Add(Fact("launch", "In which month is the launch planned?", "when the launch is planned", r.Pick(MixedCase.Months), "", "Launch is planned for {v}."));
            ret.Add(Fact("sponsor", "Which department sponsors the project?", "which department sponsors the project", r.Pick(_Departments), "", "The project is sponsored by the {v} department."));
            ret.Add(Fact("language", "Which programming language is the service written in?", "which programming language the service is written in", r.Pick(_Languages), "", "The service is written in {v}."));
            ret.Add(Fact("review", "On which weekday are budget reviews held?", "when budget reviews are held", r.Pick(_Weekdays), "", "Budget reviews are held every {v}."));

            IReadOnlyList<IReadOnlyList<string>> banks = new List<IReadOnlyList<string>> { MixedCase.FirstNames, _Vendors, _Cities, _Databases, _Weekdays, _Weekdays, MixedCase.Months, _Departments, _Languages, _Weekdays };
            Accept(ret, "city", "in {v}");
            Accept(ret, "launch", "in {v}");
            Accept(ret, "sponsor", "{v} department");
            Accept(ret, "review", "{v}s", "every {v}", "on {v}s", "each {v}");
            for (int i = 0; i < ret.Count; i++)
            {
                MemoFact f = ret[i];
                if (String.IsNullOrEmpty(f.Invented)) f.Invented = Other(r, banks[i], f.Value);
                f.InventedSentence = Sentence(i, f.Invented);
            }
            return ret;
        }

        private static string Sentence(int index, string value)
        {
            string[] templates = new string[]
            {
                "The project is led by {v}.", "Hardware is supplied by {v}.", "The team is based in {v}.", "The new system will store its data in {v}.",
                "There are {v} engineers on the team.", "The plan decommissions {v} servers.", "Launch is planned for {v}.",
                "The project is sponsored by the {v} department.", "The service is written in {v}.", "Budget reviews are held every {v}."
            };
            return templates[index].Replace("{v}", value, StringComparison.Ordinal);
        }

        private static MemoFact Fact(string key, string question, string topic, string value, string invented, string template)
        {
            return new MemoFact
            {
                Key = key,
                Question = question,
                Topic = topic,
                Value = value,
                Invented = invented,
                Sentence = template.Replace("{v}", value, StringComparison.Ordinal),
                Expected = new List<string> { value, template.Replace("{v}", value, StringComparison.Ordinal) }
            };
        }

        private static void Accept(List<MemoFact> facts, string key, params string[] forms)
        {
            MemoFact f = facts.First(x => x.Key == key);
            foreach (string form in forms) f.Expected.Add(form.Replace("{v}", f.Value, StringComparison.Ordinal));
        }

        private static string Other(SeededRandom r, IReadOnlyList<string> bank, string not)
        {
            List<string> options = bank.Where(b => !String.Equals(b, not, StringComparison.Ordinal)).ToList();
            return r.Pick(options);
        }

        private static string Num(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
