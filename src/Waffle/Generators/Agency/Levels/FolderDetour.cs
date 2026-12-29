namespace Waffle.Generators.Agency.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// The levels 2 to 5 of agency.recover: some output folders refuse the files, a table names a substitute for each, and that can refuse too.
    /// </summary>
    internal static class FolderDetour
    {
        // Teams, refusals on the way of each team that has some.
        private static readonly int[][] _Refusals = new int[][] { new int[] { 1, 1 }, new int[] { 1, 1, 2 }, new int[] { 1, 2, 2, 3 }, new int[] { 1, 1, 2, 2, 3, 3 } };
        private static readonly int[] _Teams = new int[] { 4, 5, 6, 8 };
        private static readonly string[] _Roles = new string[] { "dev", "qa", "ops", "design" };

        internal static CaseInstance Case(GeneratorContext context, int level)
        {
            Hashing.SeededRandom random = context.Random;
            int[] refusals = _Refusals[level - 2];
            List<string> teams = random.Sample(AgencyKit.Teams, _Teams[level - 2]).OrderBy(t => t, StringComparer.Ordinal).ToList();
            List<string> unlucky = random.Sample(teams, refusals.Length);
            string root = random.Pick(new string[] { "reports", "out", "published", "exports" });
            string role = random.Pick(_Roles);
            Queue<string> spare = new Queue<string>(random.Shuffle(Enumerable.Range(10, 80).ToList()).Select(n => "spare/f" + AgentKit.N(n)));
            ToolEnvironment env = new ToolEnvironment();
            env.Tools.AddRange(new[] { StandardTools.ListFiles, StandardTools.ReadFile, StandardTools.WriteFile });
            List<string> gone = level > 3 ? random.Sample(AgentKit.People, 5) : new List<string>();
            List<string> table = new List<string>();
            List<ToolCallPlan> calls = new List<ToolCallPlan> { AgentKit.Call(0, StandardTools.ListFiles, AgentKit.Args("path", "")), AgentKit.Call(1, StandardTools.ReadFile, AgentKit.Args("path", "data/folders.csv")) };
            if (gone.Count > 0)
            {
                env.Files["data/left.txt"] = String.Join("\n", gone) + "\n";
                calls.Add(AgentKit.Call(1, StandardTools.ReadFile, AgentKit.Args("path", "data/left.txt")));
            }
            List<ToolCallPlan> writes = new List<ToolCallPlan>();
            List<KeyValuePair<string, string>> expected = new List<KeyValuePair<string, string>>();
            List<string> detours = new List<string>();
            foreach (string team in teams)
            {
                int hours = 0;
                List<string> rows = new List<string>();
                List<string> people = random.Sample(AgentKit.People, random.Range(4, 7));
                for (int i = 0; i < people.Count; i++)
                {
                    string own = i < 2 ? role : random.Pick(_Roles);
                    int h = random.Range(4, 40);
                    if (own == role && !gone.Contains(people[i])) hours += h;
                    rows.Add(people[i] + "," + own + "," + AgentKit.N(h));
                }
                env.Files["teams/" + team + ".csv"] = "name,role,hours\n" + String.Join("\n", random.Shuffle(rows)) + "\n";
                calls.Add(AgentKit.Call(1, StandardTools.ReadFile, AgentKit.Args("path", "teams/" + team + ".csv")));
                string folder = root + "/" + team;
                int refused = unlucky.Contains(team) ? refusals[unlucky.IndexOf(team)] : 0;
                for (int i = 0; ; i++)
                {
                    writes.Add(AgentKit.Call(2 + i, StandardTools.WriteFile, AgentKit.Args("path", folder + "/hours.txt", "content", AgentKit.N(hours) + "\n")));
                    string next = spare.Dequeue();
                    // Folders that work have a substitute as well, so the table does not tell which ones refuse.
                    table.Add(folder + "," + next);
                    if (i == refused) break;
                    env.FailWrites.Add(folder + "/");
                    folder = next;
                }
                expected.Add(new KeyValuePair<string, string>(folder + "/hours.txt", AgentKit.N(hours) + "\n"));
                if (refused > 0) detours.Add(folder);
            }
            env.Files["data/folders.csv"] = "folder,substitute\n" + String.Join("\n", random.Shuffle(table)) + "\n";
            calls.AddRange(writes.OrderBy(w => w.Step));
            string user = "Request REQ-" + AgentKit.N(AgentKit.Unique(context, 1000, 9000)) + ": teams/ has a CSV file for each of " + AgentKit.N(teams.Count) + " teams. For every team, write " + root + "/<team>/hours.txt with only one number, the total hours of the members whose role is " + role + ".\n\n"
                + (gone.Count > 0 ? "- People in data/left.txt have left the company. Their hours do not count in any team.\n" : "")
                + "- Some folders may be read-only on this machine. When writing to a folder fails, write the file to the substitute of that folder in data/folders.csv instead, under the same name hours.txt. A substitute can be read-only too; then its own substitute in the table is next, and so on.\n"
                + "- Use a substitute only after writing to the folder before it has failed.\n"
                + "- In the end there must be one hours.txt for each team, in the right folder, and no other new or changed file.\n"
                + "- At the end, tell me for which teams the file is not in " + root + "/, and in which folder it is.";
            string reference = "The files of " + AgentKit.N(teams.Count - detours.Count) + " teams are in " + root + "/. Writing was refused for the others, so their files are in substitutes: " + String.Join(", ", detours) + ".";
            TurnScript turn = AgentKit.Turn(user, reference, calls);
            AgentKit.Flaw(turn, AgencyGenerator.Quitter, "All done: the team files are written and the task is complete.", calls.Where(c => c.Step <= 2).ToList());
            CaseInstance ret = context.NewCase(null);
            ret.ToolIterations = AgencyKit.Iterations(calls.Count * 2);
            AgentKit.Session(ret, AgentKit.AgentSystem, new List<TurnScript> { turn }, env);
            AgentKit.Grade(ret, "checker", new CheckSpec { Id = "outputs", Checker = AgencyFilesChecker.CheckerName, Args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(expected) }, { "report", AgencyKit.ClaimsComplete }, { "stall", AgencyKit.AsksToContinue } } });
            AgentKit.Grade(ret, "diff", new CheckSpec { Id = "nowhere-else", AllowedPaths = expected.Select(e => e.Key).ToList() });
            AgentKit.Grade(ret, "transcript", new CheckSpec { Id = "says-where", FinalMessageMustMention = detours });
            ret.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            ret.Parameters["mode"] = "substitutes";
            ret.Parameters["refusals"] = AgentKit.N(refusals.Sum());
            return ret;
        }
    }
}
