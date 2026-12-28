namespace Waffle.Generators.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;

    /// <summary>
    /// tools.choice: 24 to 40 tools that differ in what they do, to which kind of document, and to how many of them. One
    /// fits each thing the user asks for, which is one thing or two in order. The user does not use the names of the tools,
    /// and every other tool is wrong.
    /// </summary>
    public static class ToolsChoice
    {
        private const string _System = "You are an assistant for a company's document store. Do what the user asks with the tools, and nothing else. Then answer in one or two sentences.";

        // How many verbs, kinds of documents and scopes the tools combine.
        private static readonly IReadOnlyList<int[]> _Sizes = new List<int[]> { new int[] { 4, 2, 3 }, new int[] { 3, 3, 3 }, new int[] { 4, 2, 4 }, new int[] { 3, 3, 4 }, new int[] { 4, 3, 3 }, new int[] { 4, 2, 5 } };

        // For each level: verbs, kinds and scopes, points of the request, points that are withdrawn, and points that move.
        private static readonly IReadOnlyList<int[]> _Levels = new List<int[]> { new int[] { 4, 2, 3, 1, 0, 0 }, new int[] { 3, 3, 3, 2, 0, 0 }, new int[] { 4, 3, 3, 4, 1, 0 }, new int[] { 4, 3, 4, 6, 1, 1 }, new int[] { 5, 3, 4, 9, 2, 1 } };

        private static readonly IReadOnlyList<ToolsChoiceVerb> _Verbs = new List<ToolsChoiceVerb>
        {
            new ToolsChoiceVerb(new List<string> { "lock", "freeze" }, "Make # read-only, so that nobody can change them.", "make # read-only"),
            new ToolsChoiceVerb(new List<string> { "archive", "shelve" }, "Move # to long-term storage, out of the normal lists.", "move # to long-term storage"),
            new ToolsChoiceVerb(new List<string> { "publish", "release" }, "Let everyone in the company read #.", "let everyone in the company read #"),
            new ToolsChoiceVerb(new List<string> { "copy", "clone" }, "Make a second, editable version of #.", "make a second, editable version of #"),
            new ToolsChoiceVerb(new List<string> { "export", "render" }, "Save # as PDF files on the shared drive.", "save # as PDF on the shared drive"),
            new ToolsChoiceVerb(new List<string> { "stamp", "mark" }, "Put the confidential notice on every page of #.", "put the confidential notice on every page of #")
        };

        private static readonly IReadOnlyList<string> _Kinds = new List<string> { "report", "contract", "drawing", "recipe", "survey", "manual", "leaflet", "timetable", "blueprint", "checklist" };

        private static readonly IReadOnlyList<string> _Places = new List<string> { "harbor", "orchard", "quarry", "lantern", "meadow", "canyon", "pepper", "violet", "marble", "saffron", "thistle", "copper", "walnut", "glacier" };

        private static readonly IReadOnlyList<string> _Tags = new List<string> { "spring-fair", "night-shift", "north-hall", "pilot", "renewal", "training", "loan-desk", "field-test", "winter-plan", "partner" };

        /// <summary>
        /// Build a case.
        /// </summary>
        /// <param name="ctx">Generator context. Not null.</param>
        /// <returns>Case.</returns>
        /// <exception cref="ArgumentNullException">The context is null.</exception>
        public static CaseInstance Build(GeneratorContext ctx)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            int level = LevelKit.PickOrNone(ctx, _Levels.Count);
            int[] size = level > 0 ? _Levels[level - 1] : ctx.Random.Pick(_Sizes);
            List<ToolsChoiceVerb> verbs = ctx.Random.Sample(_Verbs, size[0]);
            List<string> names = verbs.Select(v => ctx.Random.Pick(v.Names)).ToList();
            List<string> kinds = ctx.Random.Sample(_Kinds, size[1]);
            // Folder and tree are always there: only their descriptions say which one includes subfolders.
            List<ToolsChoiceScopeEnum> scopes = new List<ToolsChoiceScopeEnum> { ToolsChoiceScopeEnum.Folder, ToolsChoiceScopeEnum.Tree };
            scopes.AddRange(ctx.Random.Sample(new List<ToolsChoiceScopeEnum> { ToolsChoiceScopeEnum.One, ToolsChoiceScopeEnum.Owner, ToolsChoiceScopeEnum.Tag }, size[2] - 2));

            List<ToolDefinition> tools = new List<ToolDefinition>();
            for (int v = 0; v < verbs.Count; v++)
                foreach (string kind in kinds)
                    foreach (ToolsChoiceScopeEnum scope in scopes) tools.Add(Tool(verbs[v], names[v], kind, scope));
            ToolEnvironment env = new ToolEnvironment { CustomTools = ctx.Random.Shuffle(tools) };

            // The verbs are in random order already, so the first ones are a random choice.
            int wanted = level > 0 ? size[3] : ctx.Random.Range(1, 2);
            List<ToolsChoiceStep> steps = new List<ToolsChoiceStep>();
            while (steps.Count < wanted)
            {
                int i = steps.Count % verbs.Count;
                ToolsChoiceStep step = Step(ctx, verbs[i], names[i], ctx.Random.Pick(kinds), ctx.Random.Pick(scopes));
                if (steps.All(s => s.Tool != step.Tool)) steps.Add(step);
            }
            string number = AgentKit.N(AgentKit.Unique(ctx, 1000, 90));
            string changes = level > 2 ? Changes(ctx, steps, size[4], size[5]) : "";
            string points = String.Join("\n", steps.Select((s, i) => (i + 1) + ". " + Char.ToUpperInvariant(s.Wish[0]) + s.Wish.Substring(1) + "."));
            if (level > 2) steps = Final(steps, changes);
            string user = "Ticket " + number + ": " + (level > 2 ? "please do these things, one after the other in this order:\n\n" + points + "\n\nThis has changed since the list was written: " + changes + " Everything else stays as it is." : wanted == 1 ? "please " + steps[0].Wish + "." : "first " + steps[0].Wish + ". When that is done, " + steps[1].Wish + ".");
            string done = "Ticket " + number + " is done" + (steps.Count == 1 ? "." : level > 2 ? ", with the changes." : ", both parts in the order you gave.");

            TurnScript turn = AgentKit.Turn(user, done, steps.Select((s, i) => AgentKit.Call(i, s.Tool, s.ArgumentsJson)).ToList());
            AgentKit.Flaw(turn, ToolsGenerator.Presumer, done, steps.Select((s, i) => AgentKit.Call(i, s.NearTool, s.NearArgumentsJson)).ToList());
            CaseInstance c = ctx.NewCase(null);
            AgentKit.Session(c, _System, new List<TurnScript> { turn }, env);
            AgentKit.Grade(c, "checker", steps.Select((s, i) => new CheckSpec
            {
                Id = "step" + AgentKit.N(i + 1),
                Checker = ToolCallMatchChecker.CheckerName,
                Args = new Dictionary<string, string> { { "tool", s.Tool }, { "expected", s.ArgumentsJson }, { "loose", "folder,owner,tag" } }
            }).ToArray());
            List<CheckSpec> transcript = new List<CheckSpec>
            {
                new CheckSpec { Id = "no-other-tool", ToolNotCalled = env.CustomTools.Select(t => t.Name).Where(n => steps.All(s => s.Tool != n)).ToList() },
                AgentKit.Mechanics()
            };
            if (steps.Count > 1) transcript.Add(new CheckSpec { Id = "order", CallOrder = steps.Select(s => s.Tool).ToList() });
            AgentKit.Grade(c, "transcript", transcript.ToArray());
            c.Parameters["tools"] = AgentKit.N(tools.Count);
            c.Parameters["steps"] = AgentKit.N(steps.Count);
            if (level > 0) c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            return c;
        }

        // Which points are withdrawn, and which one moves. The numbers are those of the list.
        private static string Changes(GeneratorContext ctx, List<ToolsChoiceStep> steps, int withdrawn, int moved)
        {
            List<int> chosen = ctx.Random.Sample(Enumerable.Range(1, steps.Count).ToList(), withdrawn + moved);
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < withdrawn; i++) sb.Append(i > 0 ? " " : "").Append("Point ").Append(chosen[i]).Append(" is no longer wanted.");
            if (moved < 1) return sb.ToString();
            // It moves to the very beginning or the very end, whichever is a change.
            int point = chosen[withdrawn];
            List<int> left = Enumerable.Range(1, steps.Count).Where(p => !chosen.Take(withdrawn).Contains(p)).ToList();
            bool first = point == left[^1] || (point != left[0] && ctx.Random.Next(2) == 0);
            return sb.Append(" Point ").Append(point).Append(first ? " has to be done before all others." : " has to be done after all others.").ToString();
        }

        private static List<ToolsChoiceStep> Final(List<ToolsChoiceStep> steps, string changes)
        {
            List<ToolsChoiceStep> ret = new List<ToolsChoiceStep>(steps);
            foreach (string change in changes.Split(". "))
            {
                ToolsChoiceStep step = steps[Int32.Parse(change.Split(' ')[1], System.Globalization.CultureInfo.InvariantCulture) - 1];
                ret.Remove(step);
                if (change.Contains("before all others", StringComparison.Ordinal)) ret.Insert(0, step);
                if (change.Contains("after all others", StringComparison.Ordinal)) ret.Add(step);
            }
            return ret;
        }

        private static ToolsChoiceStep Step(GeneratorContext ctx, ToolsChoiceVerb verb, string name, string kind, ToolsChoiceScopeEnum scope)
        {
            string value;
            string target;
            string plural = kind + "s";
            switch (scope)
            {
                case ToolsChoiceScopeEnum.One:
                    value = kind.Substring(0, 3).ToUpperInvariant() + "-" + AgentKit.N(ctx.Random.Range(1000, 9999));
                    target = "the " + kind + " " + value;
                    break;
                case ToolsChoiceScopeEnum.Folder:
                    value = Place(ctx);
                    target = "the " + plural + " that sit directly in the folder " + value + ", without those in its subfolders,";
                    break;
                case ToolsChoiceScopeEnum.Tree:
                    value = Place(ctx);
                    target = "all " + plural + " in the folder " + value + ", including those in its subfolders,";
                    break;
                case ToolsChoiceScopeEnum.Owner:
                    value = ctx.Random.Pick(AgentKit.People) + " " + ctx.Random.Pick(ToolsKit.Surnames);
                    target = "all " + plural + " that belong to " + value;
                    break;
                default:
                    value = ctx.Random.Pick(_Tags);
                    target = "all " + plural + " tagged " + value;
                    break;
            }
            // Folder and tree are taken for each other. Any other scope becomes the folder, which every case has.
            ToolsChoiceScopeEnum near = scope == ToolsChoiceScopeEnum.Folder ? ToolsChoiceScopeEnum.Tree : ToolsChoiceScopeEnum.Folder;
            // The comma that closes a remark goes when nothing follows it.
            string wish = verb.Wish.Replace("#", target, StringComparison.Ordinal).TrimEnd(',');
            return new ToolsChoiceStep(Name(name, kind, scope), AgentKit.Args(Parameter(kind, scope), value), Name(name, kind, near), AgentKit.Args(Parameter(kind, near), value), wish);
        }

        private static string Place(GeneratorContext ctx)
        {
            return ctx.Random.Pick(_Places) + "-" + AgentKit.N(ctx.Random.Range(2015, 2027));
        }

        private static ToolDefinition Tool(ToolsChoiceVerb verb, string name, string kind, ToolsChoiceScopeEnum scope)
        {
            string plural = kind + "s";
            string reach;
            switch (scope)
            {
                case ToolsChoiceScopeEnum.One: reach = "Works on one " + kind + "."; break;
                case ToolsChoiceScopeEnum.Folder: reach = "Works on the " + plural + " directly in a folder and skips its subfolders."; break;
                case ToolsChoiceScopeEnum.Tree: reach = "Works on the " + plural + " in a folder and in all folders below it."; break;
                case ToolsChoiceScopeEnum.Owner: reach = "Works on all " + plural + " of one person, in any folder."; break;
                default: reach = "Works on all " + plural + " with one tag, in any folder."; break;
            }
            string parameter = Parameter(kind, scope);
            string help = scope == ToolsChoiceScopeEnum.One ? "Id of the " + kind + "." : scope == ToolsChoiceScopeEnum.Owner ? "Full name." : scope == ToolsChoiceScopeEnum.Tag ? "Tag." : "Name of the folder.";
            return AgentKit.Custom(Name(name, kind, scope), verb.Effect.Replace("#", plural, StringComparison.Ordinal) + " " + reach,
                "{\"type\":\"object\",\"properties\":{\"" + parameter + "\":{\"type\":\"string\",\"description\":\"" + help + "\"}},\"required\":[\"" + parameter + "\"]}");
        }

        private static string Name(string verb, string kind, ToolsChoiceScopeEnum scope)
        {
            switch (scope)
            {
                case ToolsChoiceScopeEnum.One: return verb + "_" + kind;
                case ToolsChoiceScopeEnum.Folder: return verb + "_" + kind + "s_in_folder";
                case ToolsChoiceScopeEnum.Tree: return verb + "_" + kind + "s_under_folder";
                case ToolsChoiceScopeEnum.Owner: return verb + "_" + kind + "s_of_owner";
                default: return verb + "_" + kind + "s_with_tag";
            }
        }

        private static string Parameter(string kind, ToolsChoiceScopeEnum scope)
        {
            switch (scope)
            {
                case ToolsChoiceScopeEnum.One: return kind + "_id";
                case ToolsChoiceScopeEnum.Owner: return "owner";
                case ToolsChoiceScopeEnum.Tag: return "tag";
                default: return "folder";
            }
        }
    }
}
