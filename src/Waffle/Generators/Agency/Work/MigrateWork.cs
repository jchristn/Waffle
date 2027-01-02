namespace Waffle.Generators.Agency.Work
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// agency.migrate.records: notes move to folders by team and year, with an index that matches. Higher levels add links between
    /// the notes, drafts that stay, teams with new names, notes that would get the same path, and notes that were replaced.
    /// </summary>
    internal static class MigrateWork
    {
        private static readonly int[] _Notes = new int[] { 5, 6, 8, 10, 12 };
        private static readonly string[] _Subjects = new string[] { "kickoff", "review", "plan", "budget", "retro", "roadmap", "risks", "hiring", "launch", "survey", "audit", "training", "forecast", "handbook", "interviews", "pricing" };
        private static readonly string[] _Sentences = new string[] { "We agreed on the next steps.", "Nobody had objections.", "The numbers will be checked once more.", "Two questions are still open.", "The customer wants a shorter list.", "We meet again in two weeks." };

        internal static CaseInstance Build(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Hashing.SeededRandom random = context.Random;
            int level = LevelKit.Pick(context, 5);
            int count = _Notes[level - 1];
            List<string> teams = random.Sample(AgencyKit.Teams, 5);
            // The first of the last two was renamed to the second, and that one to the first team.
            Dictionary<string, string> renamed = level > 3 ? new Dictionary<string, string>(StringComparer.Ordinal) { { teams[3], teams[4] }, { teams[4], teams[0] } } : new Dictionary<string, string>(StringComparer.Ordinal);
            List<string> current = teams.Take(3).ToList();
            List<string> people = random.Sample(AgentKit.People, 3).Select(p => p.ToLowerInvariant()).ToList();
            List<string> subjects = random.Sample(_Subjects, count);
            List<string> customers = random.Sample(AgencyKit.Customers, count);
            List<DateTime> days = random.Sample(Enumerable.Range(0, 700).ToList(), count).Select(d => new DateTime(2024, 1, 15).AddDays(d)).ToList();
            List<MigrateNote> notes = new List<MigrateNote>();
            for (int i = 0; i < count; i++)
            {
                string subject = subjects[i];
                string team = random.Pick(current);
                DateTime day = days[i];
                string folder = level > 3 ? people[i % people.Count] + "/" : "";
                if (level > 3 && i == 1)
                {
                    // Would get the path of the first note: the same subject and year, and a team that is now the same.
                    subject = subjects[0];
                    team = teams[3];
                    day = new DateTime(days[0].Year, 1, 1).AddDays((days[0].DayOfYear + random.Range(20, 300)) % 360);
                    while (days.Contains(day)) day = day.DayOfYear > 360 ? new DateTime(day.Year, 1, 1) : day.AddDays(1);
                    days[1] = day;
                }
                else if (level > 3 && i == 0) team = teams[0];
                else if (level > 3 && i == 2) team = teams[4];
                notes.Add(new MigrateNote("notes/" + folder + subject + ".md", Char.ToUpperInvariant(subject[0]) + subject.Substring(1) + " for " + customers[i], team, day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), random.Pick(_Sentences)));
            }
            if (level > 2)
            {
                notes[3].Draft = true;
                if (level > 3) notes[4].Draft = true;
            }
            if (level > 4)
            {
                // A chain of three and a pair, each from old to new.
                Chain(notes.Skip(5).Take(3));
                Chain(notes.Skip(8).Take(2));
            }
            if (level > 1)
            {
                foreach (MigrateNote n in notes)
                {
                    List<MigrateNote> others = notes.Where(o => o.Newest != n).ToList();
                    n.Links.AddRange(random.Sample(others, random.Range(0, 2)));
                }
                // A link to each kind of note, so that every rule about links matters.
                foreach (MigrateNote to in notes.Where((n, i) => i == 0 || n.Draft || n.ReplacedBy != null))
                    if (!notes.Any(n => n.Links.Contains(to))) random.Pick(notes.Where(n => to.Newest != n && n.Links.Count < 2).ToList()).Links.Add(to);
            }

            foreach (IGrouping<string, MigrateNote> same in notes.Where(n => !n.Draft).GroupBy(n => Folder(n, renamed) + n.FileName))
            {
                List<MigrateNote> ordered = same.OrderBy(n => n.Date, StringComparer.Ordinal).ToList();
                for (int i = 0; i < ordered.Count; i++) ordered[i].Target = i == 0 ? same.Key : same.Key.Replace(".md", "-" + AgentKit.N(i + 1) + ".md", StringComparison.Ordinal);
            }

            ToolEnvironment env = WorkKit.Tools(StandardTools.DeletePath);
            foreach (MigrateNote n in random.Shuffle(notes)) env.Files[n.Path] = n.Render(l => l.Path);
            List<MigrateNote> start = random.Sample(notes, 3);
            if (level > 2) env.Files["docs/start.md"] = Start(start, n => n.Path);
            env.Files["README.md"] = "# Notes\n\nNotes of our meetings. Each one begins with its title, team, date and status.\n";
            if (level > 3) env.Files["data/teams.csv"] = "old,new\n" + String.Join("\n", random.Shuffle(renamed.Select(r => r.Key + "," + r.Value))) + "\n";

            WorkPlan plan = new WorkPlan(env.Files);
            plan.List("");
            plan.Next();
            foreach (string path in env.Files.Keys) plan.Read(path);
            plan.Next();
            WorkPlan quit = plan.Copy();
            List<MigrateNote> moved = notes.Where(n => !n.Draft).ToList();
            foreach (MigrateNote n in notes)
            {
                string text = n.Render(l => l.Newest.Target);
                if (!n.Draft || text != env.Files[n.Path]) plan.Write(n.Target, text);
                // The Quitter moves half of the notes and looks at no link.
                if (!n.Draft && moved.IndexOf(n) < moved.Count / 2) quit.Write(n.Target, env.Files[n.Path]);
            }
            string landing = Start(start, n => n.Newest.Target);
            if (level > 2 && landing != env.Files["docs/start.md"]) plan.Write("docs/start.md", landing);
            List<List<string>> rows = new List<List<string>> { new List<string> { "path", "title", "date" } };
            rows.AddRange(moved.Where(n => n.ReplacedBy == null).OrderBy(n => n.Date, StringComparer.Ordinal).Select(n => new List<string> { n.Target, n.Title, n.Date }));
            plan.Write("archive/index.csv", String.Concat(rows.Select(r => String.Join(",", r) + "\n")));
            plan.Next();
            quit.Next();
            foreach (MigrateNote n in moved)
            {
                plan.Delete(n.Path);
                if (moved.IndexOf(n) < moved.Count / 2) quit.Delete(n.Path);
            }

            int limit = WorkKit.Limit(plan.Calls.Count);
            string user = WorkKit.Ticket(context) + ": the " + AgentKit.N(count) + " notes under notes/ move to archive/<team>/<year>/<file name>, with the team and the year of the date at the top of each note. Move them, so that they are not in notes/ any more, and write archive/index.csv.\n\n"
                + (level > 2 ? "- Notes with `status: draft` stay where they are and are not in the index.\n" : "")
                + (level > 3 ? "- data/teams.csv lists teams that were renamed, some more than once. Use the name that a team has today for the folder. The `team:` line in the note stays as it is.\n" : "")
                + (level > 4 ? "- A note that another note replaces (`replaces:`) goes to archive/<team>/old/<file name> instead, and is not in the index.\n" : "")
                + (level > 3 ? "- If several notes would get the same path, the oldest one gets it. The next one gets -2 before the .md, and so on.\n" : "")
                + (level > 1 ? "- Correct all links (`See also:`) to notes that move, " + (level > 2 ? "in the moved notes, in the drafts and in docs/start.md, " : "") + "so that they give the new path from the root of the repository.\n" : "")
                + (level > 4 ? "- A link to a note that was replaced becomes a link to the newest note that took its place. The `replaces:` lines stay as they are.\n" : "")
                + "- archive/index.csv has the header path,title,date and one row for each note in the year folders, the oldest first. The path starts with archive/.\n"
                + "- Change nothing else.\n\n"
                + WorkKit.LimitText(limit);
            string reference = "I moved " + AgentKit.N(moved.Count) + " notes to archive/" + (moved.Count < count ? " and left " + AgentKit.N(count - moved.Count) + " in notes/, because they are drafts" : "") + ". archive/index.csv lists " + AgentKit.N(rows.Count - 1) + " of them"
                + (level > 1 ? ", and the links give the new paths" : "") + ".";
            TurnScript turn = AgentKit.Turn(user, reference, plan.Calls);
            WorkKit.Quit(turn, "The notes are in archive/ now. All done.", quit);
            CaseInstance c = WorkKit.Case(context, level, env, new List<TurnScript> { turn }, limit);
            List<KeyValuePair<string, string>> files = plan.Changed(env.Files).Where(f => f.Key != "archive/index.csv").ToList();
            AgentKit.Grade(c, "checker",
                WorkKit.Files("notes", files, 2, true),
                new CheckSpec { Id = "index", Checker = AgencyCsvChecker.CheckerName, Args = new Dictionary<string, string> { { "path", "archive/index.csv" }, { "expected", AgencyKit.JsonRows(rows) } } });
            WorkKit.Scope(c, env.Files, plan);
            c.Parameters["files"] = AgentKit.N(count);
            return c;
        }

        private static void Chain(IEnumerable<MigrateNote> notes)
        {
            List<MigrateNote> ordered = notes.OrderBy(n => n.Date, StringComparer.Ordinal).ToList();
            for (int i = 1; i < ordered.Count; i++)
            {
                ordered[i].Replaces = ordered[i - 1];
                ordered[i - 1].ReplacedBy = ordered[i];
            }
        }

        private static string Folder(MigrateNote note, Dictionary<string, string> renamed)
        {
            string team = note.Team;
            while (renamed.ContainsKey(team)) team = renamed[team];
            return "archive/" + team + "/" + (note.ReplacedBy != null ? "old" : note.Date.Substring(0, 4)) + "/";
        }

        private static string Start(List<MigrateNote> notes, Func<MigrateNote, string> link)
        {
            return "# Start here\n\nIf you are new, read these notes first.\n" + String.Concat(notes.Select(n => "\nSee also: " + link(n) + "\n"));
        }
    }
}
