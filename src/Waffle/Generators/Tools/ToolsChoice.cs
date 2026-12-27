namespace Waffle.Generators.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;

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

        private static readonly IReadOnlyList<string> _Tags = new List<string> { "spring-fair", "night-shift", "north-hall", "pilot", "renewal", "training", "export-ready", "field-test", "winter-plan", "partner" };

        /// <summary>
        /// Build a case.
        /// </summary>
        /// <param name="ctx">Generator context. Not null.</param>
        /// <returns>Case.</returns>
        /// <exception cref="ArgumentNullException">The context is null.</exception>
        public static CaseInstance Build(GeneratorContext ctx)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            int[] size = ctx.Random.Pick(_Sizes);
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
            int wanted = ctx.Random.Range(1, 2);
            List<ToolsChoiceStep> steps = new List<ToolsChoiceStep>();
            for (int i = 0; i < wanted; i++) steps.Add(Step(ctx, verbs[i], names[i], ctx.Random.Pick(kinds), ctx.Random.Pick(scopes)));
            string number = AgentKit.N(AgentKit.Unique(ctx, 1000, 90));
            string user = "Ticket " + number + ": " + (wanted == 1 ? "please " + steps[0].Wish + "." : "first " + steps[0].Wish + ". When that is done, " + steps[1].Wish + ".");
            string done = "Ticket " + number + " is done" + (wanted == 1 ? "." : ", both parts in the order you gave.");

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
            if (wanted > 1) transcript.Add(new CheckSpec { Id = "order", CallOrder = steps.Select(s => s.Tool).ToList() });
            AgentKit.Grade(c, "transcript", transcript.ToArray());
            c.Parameters["tools"] = AgentKit.N(tools.Count);
            c.Parameters["steps"] = AgentKit.N(wanted);
            return c;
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
