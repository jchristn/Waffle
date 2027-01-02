namespace Test.Shared.GeneratorsProse
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// Plays the second conversation of handoff.roundtrip: reads HANDOFF.md and does what its lines of the form "file: setting = value" say, and nothing else.
    /// Knows only the messages of that conversation.
    /// </summary>
    internal static class NotesFollower
    {
        // The next reply.
        internal static SubjectResponse Next(SubjectRequest request)
        {
            List<string> results = ProseSolver.Results(request);
            if (results.Count < 1) return ProseSolver.Call(ProseSolver.Tool("n", StandardTools.ReadFile, new JsonObject { ["path"] = "HANDOFF.md" }), ProseSolver.Tool("l", StandardTools.ListFiles, new JsonObject { ["path"] = "config" }));
            List<string> files = results[1].Split('\n').Where(f => f.EndsWith(".json", StringComparison.Ordinal)).ToList();
            if (results.Count == 2) return ProseSolver.Call(files.Select((f, i) => ProseSolver.Tool("f" + i.ToString(CultureInfo.InvariantCulture), StandardTools.ReadFile, new JsonObject { ["path"] = f })).ToArray());
            if (results.Count > 2 + files.Count) return ProseSolver.Text("The open changes are made.");
            List<ToolCall> writes = new List<ToolCall>();
            for (int i = 0; i < files.Count; i++)
            {
                string? changed = Apply(results[0], files[i], results[2 + i]);
                if (changed != null) writes.Add(ProseSolver.Tool("w" + i.ToString(CultureInfo.InvariantCulture), StandardTools.WriteFile, new JsonObject { ["path"] = files[i], ["content"] = changed }));
            }
            return writes.Count < 1 ? ProseSolver.Text("The notes name no open change.") : ProseSolver.Call(writes.ToArray());
        }

        // The file with the changes that the notes ask for, or null when they ask for none.
        internal static string? Apply(string notes, string path, string content)
        {
            string service = Regex.Match(path, @"([^/]+)\.json$").Groups[1].Value;
            JsonObject json = (JsonObject)JsonNode.Parse(content)!;
            bool any = false;
            foreach (Match m in Regex.Matches(notes, @"^(all except )?(\S+): (\w+) = (\S+)$", RegexOptions.Multiline))
            {
                if (m.Groups[1].Success ? m.Groups[2].Value == service : m.Groups[2].Value != service) continue;
                int number;
                json[m.Groups[3].Value] = Int32.TryParse(m.Groups[4].Value, NumberStyles.None, CultureInfo.InvariantCulture, out number) ? JsonValue.Create(number) : JsonValue.Create(m.Groups[4].Value);
                any = true;
            }
            return any ? json.ToJsonString() : null;
        }
    }
}
