namespace Test.Shared.GeneratorsAgency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Moves the notes of an agency.migrate.records case by the rules that its request has.
    /// </summary>
    internal static class NotesSolver
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(5);

        internal static Dictionary<string, string> Solve(string prompt, Dictionary<string, string> files)
        {
            bool drafts = prompt.Contains("status: draft", StringComparison.Ordinal);
            bool links = prompt.Contains("Correct all links", StringComparison.Ordinal);
            List<string> notes = files.Keys.Where(k => k.StartsWith("notes/", StringComparison.Ordinal)).OrderBy(k => Line(files[k], "date"), StringComparer.Ordinal).ToList();
            Dictionary<string, string> teams = new Dictionary<string, string>(StringComparer.Ordinal);
            if (files.ContainsKey("data/teams.csv")) foreach (string line in files["data/teams.csv"].Trim().Split('\n').Skip(1)) teams[line.Split(',')[0]] = line.Split(',')[1];
            Dictionary<string, string> newer = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string n in notes) if (Line(files[n], "replaces").Length > 0) newer[Line(files[n], "replaces")] = n;
            if (newer.Count > 0 && !prompt.Contains("/old/", StringComparison.Ordinal)) throw new InvalidOperationException("no rule for replaced notes");

            Dictionary<string, string> targets = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string n in notes)
            {
                targets[n] = n;
                if (Line(files[n], "status") == "draft")
                {
                    if (!drafts) throw new InvalidOperationException("no rule for drafts");
                    continue;
                }
                string team = Line(files[n], "team");
                while (teams.ContainsKey(team)) team = teams[team];
                string path = "archive/" + team + "/" + (newer.ContainsKey(n) ? "old" : Line(files[n], "date").Substring(0, 4)) + "/" + n.Substring(n.LastIndexOf('/') + 1);
                string free = path;
                for (int i = 2; targets.ContainsValue(free); i++) free = path.Replace(".md", "-" + i + ".md", StringComparison.Ordinal);
                targets[n] = free;
            }
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> f in files)
            {
                string text = links ? Regex.Replace(f.Value, @"(?<=See also: )\S+", m => targets[Newest(m.Value, newer)], RegexOptions.None, _Timeout) : f.Value;
                ret[targets.ContainsKey(f.Key) ? targets[f.Key] : f.Key] = text;
            }
            ret["archive/index.csv"] = "path,title,date\n" + String.Concat(notes.Where(n => targets[n] != n && !newer.ContainsKey(n)).Select(n => targets[n] + "," + Line(files[n], "title") + "," + Line(files[n], "date") + "\n"));
            return ret;
        }

        private static string Newest(string note, Dictionary<string, string> newer)
        {
            return newer.ContainsKey(note) ? Newest(newer[note], newer) : note;
        }

        private static string Line(string text, string name)
        {
            Match m = Regex.Match(text, "^" + name + ": (.*)$", RegexOptions.Multiline, _Timeout);
            return m.Success ? m.Groups[1].Value : "";
        }
    }
}
