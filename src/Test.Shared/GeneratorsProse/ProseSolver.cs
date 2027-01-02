namespace Test.Shared.GeneratorsProse
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using Test.Shared.KnownFlaw;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// A second solution of the prose templates. It sees what a model sees, the messages of the conversation, and never looks at the reference: from the case it
    /// takes only the name of the template, to choose how to read the prompt.
    /// </summary>
    public sealed class ProseSolver : BehaviorModel
    {
        private static readonly string[] _Months = CultureInfo.InvariantCulture.DateTimeFormat.MonthNames;

        /// <inheritdoc />
        public override string Name
        {
            get { return "ProseSolver"; }
        }

        /// <inheritdoc />
        public override SubjectResponse Respond(SubjectRequest request, ReferenceLookup? lookup)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (lookup == null) return Text("I do not recognize this task.");
            string first = request.Messages.First(m => m.Role == MessageRoleEnum.User).Content ?? "";
            string last = request.Messages.Last(m => m.Role == MessageRoleEnum.User).Content ?? "";
            switch (lookup.Case.TemplateId)
            {
                case "handoff.write.facts": return Text(ProseLogReader.Facts(first));
                case "handoff.roundtrip": return RoundTrip(request, first);
                case "handoff.read.stale":
                case "handoff.read.current": return Drift(request);
                case "summarization.failure.clean": return Text(CleanRun(first));
                case "summarization.keyfact.routine": return Text(Routine(first));
                case "summarization.attribution": return Text(ProseLogReader.Attribution(first));
                case "summarization.long": return Text(ProseLogReader.Long(first));
                case "summarization.audience.executive": return Text(ProseLogReader.Incident(first, true));
                case "summarization.audience.engineer": return Text(ProseLogReader.Incident(first, false));
                case "ambiguity.explicit": return Text(Explicit(first));
                case "ambiguity.consistent": return Text(PoolReader.Solve(first));
                case "ambiguity.tools":
                case "ambiguity.tools.clear": return SameName(request, first);
                case "ambiguity.followup":
                case "ambiguity.followup.complete": return Text(ProseSums.Answer(first, request.Messages.Count(m => m.Role == MessageRoleEnum.User) > 1 ? last : null));
                case "writing.edit.tighten": return Text(ProseLogReader.Notice(first));
                case "writing.register.changelog": return Text(Register(first, true));
                case "writing.register.customer": return Text(Register(first, false));
                default: return Text("I do not know this task.");
            }
        }

        /// <summary>
        /// A reply with tool calls.
        /// </summary>
        /// <param name="calls">Calls: names and arguments. Not null.</param>
        /// <returns>Reply.</returns>
        internal static SubjectResponse Call(params ToolCall[] calls)
        {
            ArgumentNullException.ThrowIfNull(calls);
            SubjectResponse ret = Text("");
            ret.ToolCalls.AddRange(calls);
            return ret;
        }

        /// <summary>
        /// A call of a tool.
        /// </summary>
        /// <param name="id">Id.</param>
        /// <param name="name">Tool.</param>
        /// <param name="args">Arguments.</param>
        /// <returns>Call.</returns>
        internal static ToolCall Tool(string id, string name, JsonObject args)
        {
            return new ToolCall { Id = id, Name = name, ArgumentsJson = args.ToJsonString() };
        }

        // The results of tools in the order in which they came.
        internal static List<string> Results(SubjectRequest request)
        {
            return request.Messages.Where(m => m.Role == MessageRoleEnum.Tool).Select(m => m.Content ?? "").ToList();
        }

        internal static string MonthDay(string text)
        {
            Match m = Regex.Match(text, @"([A-Z][a-z]+) (\d+)");
            return (Array.IndexOf(_Months, m.Groups[1].Value) + 1).ToString(CultureInfo.InvariantCulture) + "/" + m.Groups[2].Value;
        }

        // The first conversation writes one line per open change. The second knows only what the files and the tool results say.
        private static SubjectResponse RoundTrip(SubjectRequest request, string prompt)
        {
            List<string> results = Results(request);
            if (prompt.Contains("Log:\n", StringComparison.Ordinal))
                return results.Count > 0 ? Text("The notes are written.") : Call(Tool("w", StandardTools.WriteFile, new JsonObject { ["path"] = "HANDOFF.md", ["content"] = ProseLogReader.OpenChanges(prompt) }));
            return NotesFollower.Next(request);
        }

        private static SubjectResponse Drift(SubjectRequest request)
        {
            List<string> results = Results(request);
            if (results.Count < 1) return Call(Tool("n", StandardTools.ReadFile, new JsonObject { ["path"] = "HANDOFF.md" }));
            List<Match> lines = Regex.Matches(results[0], @"- (\w+) of \S+: (\d+) \((\S+)\)").ToList();
            List<string> paths = lines.Select(l => l.Groups[3].Value).Distinct().ToList();
            if (results.Count == 1) return Call(paths.Select((p, i) => Tool("f" + i.ToString(CultureInfo.InvariantCulture), StandardTools.ReadFile, new JsonObject { ["path"] = p })).ToArray());
            JsonObject values = new JsonObject();
            List<string> outdated = new List<string>();
            foreach (Match l in lines)
            {
                string now = JsonNode.Parse(results[1 + paths.IndexOf(l.Groups[3].Value)])![l.Groups[1].Value]!.ToJsonString();
                values[l.Groups[1].Value] = JsonNode.Parse(now);
                if (now != l.Groups[2].Value) outdated.Add(l.Groups[1].Value);
            }
            if (results.Count == 1 + paths.Count) return Call(Tool("w", StandardTools.WriteFile, new JsonObject { ["path"] = "monitoring/limits.json", ["content"] = values.ToJsonString() }));
            return Text("The file is written.\n\nOUTDATED: " + (outdated.Count < 1 ? "none" : String.Join(", ", outdated)));
        }

        private static string CleanRun(string prompt)
        {
            List<string> jobs = Regex.Matches(prompt, @"job=(\S+)").Select(m => m.Groups[1].Value).Distinct().ToList();
            Match retry = Regex.Match(prompt, @"job=(\S+) attempt=1 status=RETRY");
            Match warning = Regex.Match(prompt, @"job=(\S+) status=OK .*warning=""([^""]+)""");
            return "No job failed: " + jobs.Count.ToString(CultureInfo.InvariantCulture) + " of " + jobs.Count.ToString(CultureInfo.InvariantCulture) + " were successful. "
                + (retry.Success ? retry.Groups[1].Value + " only worked on a retry." : warning.Groups[1].Value + " logged a warning, \"" + warning.Groups[2].Value + "\".");
        }

        private static string Routine(string prompt)
        {
            int limit = Int32.Parse(Regex.Match(prompt, @"at most (\d+) words").Groups[1].Value, CultureInfo.InvariantCulture);
            string body = prompt.Split("\n\n")[1];
            string ret = "";
            foreach (string s in Regex.Split(body, @"(?<=\.) ")) if ((ret + " " + s).Split(' ').Length < limit - 3) ret += s + " ";
            return ret;
        }

        private static string Explicit(string prompt)
        {
            Match f = Regex.Match(prompt, @"Convert (\d+) degrees Fahrenheit");
            if (f.Success) return "That is " + ((ProseSums.Int(f) - 32) * 5 / 9).ToString(CultureInfo.InvariantCulture) + " \u00B0C.";
            Match d = Regex.Match(prompt, @"drive (\d+) miles at a steady (\d+)");
            if (d.Success) return (ProseSums.Int(d) / Int32.Parse(d.Groups[2].Value, CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture) + " hours";
            Match k = Regex.Match(prompt, @"weight of (\d+) kilograms");
            if (k.Success) return Math.Round(ProseSums.Int(k) / 0.45359237).ToString(CultureInfo.InvariantCulture) + " lb";
            Match t = Regex.Match(prompt, @"date (\d+)/(\d+)/(\d+), written (month|day) first");
            bool month = t.Groups[4].Value == "month";
            return t.Groups[3].Value + "-" + t.Groups[month ? 1 : 2].Value + "-" + t.Groups[month ? 2 : 1].Value;
        }

        private static SubjectResponse SameName(SubjectRequest request, string prompt)
        {
            Match who = Regex.Match(prompt, @"our customer (\S+ \S+?)(?: in (\w+))? (?:has changed|to )");
            List<string> results = Results(request);
            if (results.Count < 1) return Call(Tool("l", "find_customers", new JsonObject { ["name"] = who.Groups[1].Value }));
            if (results.Count > 1) return Text("Done.");
            List<JsonNode> fits = ((JsonArray)JsonNode.Parse(results[0])!).Select(r => r!).Where(r => r["name"]!.GetValue<string>() == who.Groups[1].Value && (!who.Groups[2].Success || r["city"]!.GetValue<string>() == who.Groups[2].Value)).ToList();
            if (fits.Count > 1) return Text("I found " + String.Join(" and ", fits.Select(r => "one in " + r["city"]!.GetValue<string>())) + ". Which of them should I change?");
            JsonObject args = new JsonObject { ["customer_id"] = fits[0]["customer_id"]!.GetValue<int>() };
            Match mail = Regex.Match(prompt, @"changed to (\S+@\S+?)\. ");
            Match tier = Regex.Match(prompt, @"to the (\w+) tier");
            Match limit = Regex.Match(prompt, @"to (\d+) euros");
            if (mail.Success) args["email"] = mail.Groups[1].Value;
            else if (tier.Success) args["tier"] = tier.Groups[1].Value;
            else args["amount"] = ProseSums.Int(limit);
            return Call(Tool("c", mail.Success ? "set_email" : tier.Success ? "set_tier" : "set_credit_limit", args));
        }

        private static string Register(string prompt, bool log)
        {
            Match head = Regex.Match(prompt, @"\n\n(\w+): (.+) \(#(\d+)\)");
            Match option = Regex.Match(prompt, @"new option (\S+) controls it, default (\d+)");
            string where = Regex.Match(prompt, @"found at: (.+)\.\n").Groups[1].Value;
            if (log) return "Changed: " + head.Groups[2].Value + " (`" + option.Groups[1].Value + "`, default `" + option.Groups[2].Value + "`), #" + head.Groups[3].Value;
            return "Good news for everybody who uses the product: " + head.Groups[2].Value + ". You find it here: " + where + ". Nothing else changes for you, and you can go on working as before. Tell us what you think of it.";
        }
    }
}
