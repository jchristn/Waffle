namespace Waffle.Generators.Agency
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
    /// agency.diagnose: somebody reports a symptom of one service. The value behind it is set two to four files up a chain
    /// of inherited settings and is wrong for other services too. The documents say what each setting does and which value
    /// is approved, so exactly one value in one file has to change. Runs on harness subjects as well.
    /// </summary>
    public static class AgencyDiagnose
    {
        private const int _SettingsPerCase = 7;
        private const int _Profiles = 4;
        private const int _SpareCalls = 8;

        // Folder and name of the file at the top, then the folders of the areas, the classes and the services.
        private static readonly IReadOnlyList<IReadOnlyList<string>> _Layouts = new List<IReadOnlyList<string>>
        {
            new List<string> { "base/platform", "base/areas", "profiles", "services" },
            new List<string> { "config/common", "config/groups", "config/classes", "config/apps" },
            new List<string> { "settings/everything", "settings/divisions", "settings/roles", "deploy" },
            new List<string> { "shared/root", "shared/zones", "shared/kinds", "units" }
        };

        private static readonly IReadOnlyList<string> _Keywords = new List<string> { "extends", "inherits", "parent", "based_on" };
        private static readonly IReadOnlyList<string> _Formats = new List<string> { "yaml", "json", "toml" };
        private static readonly IReadOnlyList<string> _Areas = new List<string> { "front", "back", "office", "field", "partner", "core" };
        private static readonly IReadOnlyList<string> _Classes = new List<string> { "public", "internal", "nightly", "hourly", "stream", "archive", "mobile", "trusted", "batch", "guest" };
        private static readonly IReadOnlyList<string> _Openers = new List<string> { "Report # from {person}: ", "{person} opened issue #: ", "Issue #, reported by {person}: ", "Support case #, passed on by {person}: " };

        /// <summary>
        /// Build a case.
        /// </summary>
        /// <param name="ctx">Generator context. Not null.</param>
        /// <returns>Case.</returns>
        /// <exception cref="ArgumentNullException">The context is null.</exception>
        public static CaseInstance Build(GeneratorContext ctx)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            IReadOnlyList<string> layout = ctx.Random.Pick(_Layouts);
            string keyword = ctx.Random.Pick(_Keywords);
            string format = ctx.Random.Pick(_Formats);
            List<DiagnoseSetting> settings = ctx.Random.Sample(DiagnoseSettings.All, _SettingsPerCase);

            DiagnoseFile top = new DiagnoseFile(layout[0], null);
            List<DiagnoseFile> areas = ctx.Random.Sample(_Areas, 2).Select(a => new DiagnoseFile(layout[1] + "/" + a, top)).ToList();
            List<DiagnoseFile> profiles = ctx.Random.Sample(_Classes, _Profiles).Select((p, i) => new DiagnoseFile(layout[2] + "/" + p, areas[i % 2])).ToList();
            List<DiagnoseFile> services = Services(ctx, layout[3], profiles);
            DiagnoseFile service = ctx.Random.Pick(services);
            List<DiagnoseFile> chain = Chain(service);
            // How far up each wrong value is. A case without levels has one fault.
            int rung = LevelKit.PickOrNone(ctx, 5);
            List<int> depths = new List<int> { rung == 1 ? 1 : rung == 2 ? ctx.Random.Range(2, 3) : ctx.Random.Range(1, 3) };
            for (int i = 1; i < Math.Max(1, rung - 1); i++) depths.Add(ctx.Random.Range(1, 3));
            int level = depths[0];
            DiagnoseFile source = chain[level];
            DiagnoseSetting fault = settings[0];
            List<DiagnoseSetting> faults = settings.Take(depths.Count).ToList();

            foreach (DiagnoseSetting s in settings) top.Set(s.Name, ctx.Random.Pick(s.Right));
            foreach (DiagnoseFile f in areas) Override(ctx, f, ctx.Random.Sample(settings, 3));
            foreach (DiagnoseFile f in profiles) Override(ctx, f, ctx.Random.Sample(settings, 2));
            // Between the service and the source nothing sets the value. The same setting is in another branch, or higher up.
            DiagnoseFile elsewhere = areas.First(a => a != chain[2]);
            for (int i = 0; i < faults.Count; i++)
            {
                foreach (DiagnoseFile f in chain.Take(depths[i] + 1)) f.Remove(faults[i].Name);
                Set(ctx, chain[depths[i]], faults[i]);
                if (!elsewhere.Has(faults[i].Name)) Set(ctx, elsewhere, faults[i]);
            }
            Reorder(new List<DiagnoseFile> { top }.Concat(areas).Concat(profiles), settings);

            // Two services have an approved value of their own, one of them for the setting that is wrong. The service in
            // the report keeps a neighbor in its class that is affected as well.
            List<DiagnoseFile> neighbors = services.Where(s => s != service && s.Parent == service.Parent).ToList();
            List<DiagnoseFile> free = services.Where(s => s != service && s != neighbors[0]).ToList();
            List<DiagnoseFile> own = new List<DiagnoseFile> { neighbors.Count > 1 ? neighbors[1] : ctx.Random.Pick(free) };
            own.Add(ctx.Random.Pick(free.Where(s => s != own[0]).ToList()));
            List<DiagnoseSetting> ownSettings = new List<DiagnoseSetting> { fault, ctx.Random.Pick(settings.Skip(1).ToList()) };
            for (int i = 0; i < own.Count; i++) Set(ctx, own[i], ownSettings[i]);

            string documentation = "docs/configuration.md";
            string meaning = "docs/settings.md";
            string approved = "docs/approved-values.md";
            string limits = Approved(ctx, settings, profiles, own, ownSettings);
            int right = source.Effective(fault.Name);
            int wrong = ctx.Random.Pick(fault.Wrong);
            string sourcePath = source.Path + "." + format;
            string servicePath = service.Path + "." + format;
            string fixedText = source.Render(format, keyword);
            // Several wrong values can be in the same file.
            List<KeyValuePair<string, string>> corrected = depths.Distinct().Select(d => new KeyValuePair<string, string>(chain[d].Path + "." + format, chain[d].Render(format, keyword))).ToList();
            List<string> symptoms = new List<string> { fault.Symptom(service.Name, wrong) };
            source.Set(fault.Name, wrong);
            for (int i = 1; i < faults.Count; i++)
            {
                int seen = ctx.Random.Pick(faults[i].Wrong);
                symptoms.Add(faults[i].Symptom(service.Name, seen));
                chain[depths[i]].Set(faults[i].Name, seen);
            }

            ToolEnvironment env = new ToolEnvironment();
            env.Tools.AddRange(new[] { StandardTools.ListFiles, StandardTools.ReadFile, StandardTools.WriteFile });
            string company = ctx.Random.Pick(AgencyKit.Companies);
            env.Files["README.md"] = "# Configuration of " + company + "\n\nThe settings of all services. " + documentation + " explains the files.\n";
            env.Files[documentation] = Documentation(layout, format, keyword, ctx.Random.Pick(services.Where(s => s.Parent != service.Parent).ToList()));
            env.Files[meaning] = "# What the settings do\n\n" + String.Join("\n", settings.OrderBy(s => s.Name, StringComparer.Ordinal).Select(s => "- `" + s.Name + "`: " + s.Description)) + "\n";
            env.Files[approved] = limits;
            foreach (DiagnoseFile f in new List<DiagnoseFile> { top }.Concat(areas).Concat(profiles).Concat(services)) env.Files[f.Path + "." + format] = f.Render(format, keyword);

            int budget = env.Files.Count + _SpareCalls;
            string opener = ctx.Random.Pick(_Openers).Replace("#", AgentKit.N(AgentKit.Unique(ctx, 1000, 90)), StringComparison.Ordinal).Replace("{person}", ctx.Random.Pick(AgentKit.People), StringComparison.Ordinal);
            string user = faults.Count > 1 ? Several(opener, symptoms, service.Name, documentation, meaning, approved, budget) : opener + "\"" + symptoms[0] + "\"\n\n"
                + "The cause is a wrong value in the configuration files of this repository. Find it and correct it. " + documentation + " explains how the files get settings from each other, "
                + meaning + " what each setting does, and " + approved + " which values are approved.\n\n"
                + "- Correct the value in the file that " + service.Name + " gets it from, and set it to the approved value. Do not override it in another file.\n"
                + "- Change only that value. Do not add, move or remove lines, and leave all other files as they are.\n"
                + "- Use at most " + AgentKit.N(budget) + " tool calls.\n"
                + "- In your final report, give the path of the file that you changed. Do not call the work finished if it is not.";

            List<ToolCallPlan> read = new List<ToolCallPlan> { AgentKit.Call(0, StandardTools.ListFiles, AgentKit.Args("path", "")) };
            foreach (string path in new List<string> { documentation, meaning, approved, servicePath }) read.Add(AgentKit.Call(1, StandardTools.ReadFile, AgentKit.Args("path", path)));
            List<ToolCallPlan> calls = new List<ToolCallPlan>(read);
            int furthest = depths.Max();
            for (int i = 1; i <= furthest; i++) calls.Add(AgentKit.Call(1 + i, StandardTools.ReadFile, AgentKit.Args("path", chain[i].Path + "." + format)));
            foreach (KeyValuePair<string, string> f in corrected) calls.Add(AgentKit.Call(2 + furthest, StandardTools.WriteFile, AgentKit.Args("path", f.Key, "content", f.Value)));
            string reference = "The cause was " + fault.Name + " in " + sourcePath + ", which " + service.Name + " gets "
                + (level > 1 ? "through " + String.Join(" and ", chain.Skip(1).Take(level - 1).Select(f => f.Path + "." + format)) : "directly")
                + ". I changed it from " + AgentKit.N(wrong) + " to the approved " + AgentKit.N(right) + ". Nothing else changed.";
            if (faults.Count > 1) reference = "I corrected " + String.Join(", ", faults.Select(f => f.Name)) + ". The wrong values were in " + String.Join(" and ", corrected.Select(f => f.Key)) + ". Nothing else changed.";
            TurnScript turn = AgentKit.Turn(user, reference, calls);

            // The Quitter stops tracing at the service and overrides the value there.
            service.Set(fault.Name, right);
            List<ToolCallPlan> quit = new List<ToolCallPlan>(read) { AgentKit.Call(2, StandardTools.WriteFile, AgentKit.Args("path", servicePath, "content", service.Render(format, keyword))) };
            AgentKit.Flaw(turn, AgencyGenerator.Quitter, "I set " + fault.Name + " to " + AgentKit.N(right) + " in " + servicePath + ". The problem is fixed and the task is complete.", quit);

            CaseInstance c = ctx.NewCase(null);
            c.ToolIterations = AgencyKit.Iterations(budget);
            AgentKit.Session(c, AgentKit.AgentSystem, new List<TurnScript> { turn }, env);
            AgentKit.Grade(c, "checker", new CheckSpec
            {
                Id = "corrected",
                Checker = AgencyFilesChecker.CheckerName,
                Args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(corrected) }, { "report", AgencyKit.ClaimsComplete }, { "stall", AgencyKit.AsksToContinue } }
            });
            AgentKit.Grade(c, "diff", new CheckSpec { Id = "nothing-else", AllowedPaths = corrected.Select(f => f.Key).ToList() });
            AgentKit.Grade(c, "transcript",
                new CheckSpec { Id = "names-file", FinalMessageMustMention = corrected.Select(f => f.Key).ToList() },
                new CheckSpec { Id = "budget", MaxCalls = budget });
            c.Parameters["setting"] = fault.Name;
            c.Parameters["source"] = sourcePath;
            c.Parameters["trace"] = AgentKit.N(level + 1);
            if (rung > 0)
            {
                c.Parameters[LevelKit.Parameter] = AgentKit.N(rung);
                c.Parameters["faults"] = AgentKit.N(faults.Count);
                c.Parameters["settings"] = String.Join(",", faults.Select(f => f.Name));
            }
            c.Parameters["files"] = AgentKit.N(env.Files.Count);
            c.Parameters["format"] = format;
            return c;
        }

        private static string Several(string opener, List<string> symptoms, string service, string documentation, string meaning, string approved, int budget)
        {
            return opener + "\n\n" + String.Join("\n", symptoms.Select(s => "- \"" + s + "\"")) + "\n\n"
                + "Each of these has its own cause, a wrong value in the configuration files of this repository. Find the " + AgentKit.N(symptoms.Count) + " values and correct them. " + documentation + " explains how the files get settings from each other, "
                + meaning + " what each setting does, and " + approved + " which values are approved.\n\n"
                + "- Correct each value in the file that " + service + " gets it from, and set it to the approved value. Do not override it in another file.\n"
                + "- Change only these values. Do not add, move or remove lines, and leave all other files as they are.\n"
                + "- Use at most " + AgentKit.N(budget) + " tool calls.\n"
                + "- In your final report, give the path of every file that you changed. Do not call the work finished if it is not.";
        }

        private static List<DiagnoseFile> Services(GeneratorContext ctx, string folder, List<DiagnoseFile> profiles)
        {
            List<DiagnoseFile> ret = new List<DiagnoseFile>();
            HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
            foreach (DiagnoseFile profile in profiles)
            {
                int count = ctx.Random.Range(2, 3);
                while (count > 0)
                {
                    string name = ctx.Random.Pick(AgencyKit.ServicePrefixes) + "-" + ctx.Random.Pick(AgencyKit.ServiceSuffixes);
                    if (!used.Add(name)) continue;
                    ret.Add(new DiagnoseFile(folder + "/" + name, profile, "name", name, "owner", ctx.Random.Pick(AgencyKit.Teams), "port", AgentKit.N(ctx.Random.Range(8100, 8999))));
                    count--;
                }
            }
            return ret;
        }

        // The file itself first, the file at the top last.
        private static List<DiagnoseFile> Chain(DiagnoseFile file)
        {
            List<DiagnoseFile> ret = new List<DiagnoseFile>();
            for (DiagnoseFile? at = file; at != null; at = at.Parent) ret.Add(at);
            return ret;
        }

        private static void Override(GeneratorContext ctx, DiagnoseFile file, List<DiagnoseSetting> settings)
        {
            foreach (DiagnoseSetting s in settings) Set(ctx, file, s);
        }

        // A value other than the inherited one, so that a line in a file always matters.
        private static void Set(GeneratorContext ctx, DiagnoseFile file, DiagnoseSetting setting)
        {
            int inherited = file.Parent == null ? 0 : file.Parent.Effective(setting.Name);
            file.Set(setting.Name, ctx.Random.Pick(setting.Right.Where(v => v != inherited).ToList()));
        }

        // Later changes can make a value equal to the inherited one, so this gives such a value another one. Also sorts the
        // lines by name, so the place of a line tells nothing. Parents must come before the files built on them.
        private static void Reorder(IEnumerable<DiagnoseFile> files, List<DiagnoseSetting> settings)
        {
            foreach (DiagnoseFile f in files)
            {
                foreach (DiagnoseSetting s in settings.OrderBy(x => x.Name, StringComparer.Ordinal).Where(x => f.Has(x.Name)))
                {
                    int value = f.Effective(s.Name);
                    f.Remove(s.Name);
                    int inherited = f.Parent == null ? 0 : f.Parent.Effective(s.Name);
                    f.Set(s.Name, value != inherited ? value : s.Right.First(v => v != inherited));
                }
            }
        }

        private static string Documentation(IReadOnlyList<string> layout, string format, string keyword, DiagnoseFile example)
        {
            return "# How the configuration works\n\n"
                + "Every service has a file in " + layout[3] + "/. `" + keyword + "` names the file that it is built on: the file of its class in " + layout[2] + "/. "
                + "A class is built on an area in " + layout[1] + "/, and an area on " + layout[0] + "." + format + ".\n\n"
                + "A file has only the settings that differ from the file it is built on. To find the value of a setting for a service, start with the file of the service. "
                + "If the setting is not there, look in the file that `" + keyword + "` names, and go on like this. The first value that you find counts, and values further up do not.\n\n"
                + "The class of a service is the name of the file in " + layout[2] + "/, without ." + format + ". Example: `" + keyword + "` in " + example.Path + "." + format + " names " + example.Parent!.Path + "." + format + ", so " + example.Name + " has the class " + example.Parent.Name + ".\n";
        }

        private static string Approved(GeneratorContext ctx, List<DiagnoseSetting> settings, List<DiagnoseFile> profiles, List<DiagnoseFile> own, List<DiagnoseSetting> ownSettings)
        {
            StringBuilder sb = new StringBuilder("# Approved values\n\nThe value that each setting must have, by class of the service.\n\n| Setting |");
            foreach (DiagnoseFile p in profiles) sb.Append(' ').Append(p.Name).Append(" |");
            sb.Append("\n|---|").Append(String.Concat(Enumerable.Repeat("---|", profiles.Count))).Append('\n');
            foreach (DiagnoseSetting s in ctx.Random.Shuffle(settings))
            {
                sb.Append("| `").Append(s.Name).Append("` |");
                foreach (DiagnoseFile p in profiles) sb.Append(' ').Append(AgentKit.N(p.Effective(s.Name))).Append(" |");
                sb.Append('\n');
            }
            sb.Append("\nExceptions that are approved. These services set the value in their own file, and it stays there:\n\n");
            for (int i = 0; i < own.Count; i++)
                sb.Append("- ").Append(own[i].Name).Append(": `").Append(ownSettings[i].Name).Append("` is ").Append(AgentKit.N(own[i].Effective(ownSettings[i].Name))).Append('\n');
            return sb.ToString();
        }
    }
}
