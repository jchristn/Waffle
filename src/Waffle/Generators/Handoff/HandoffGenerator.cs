namespace Waffle.Generators.Handoff
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.AgentShared;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// Generates the handoff templates: carrying out another agent's plan, applying a reviewer's findings, and writing
    /// a handoff another reader can work from.
    /// </summary>
    public class HandoffGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "handoff"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            switch (context.Template.Id)
            {
                case "handoff.read.plan": return new List<CaseInstance> { ReadPlan(context) };
                case "handoff.read.findings": return new List<CaseInstance> { ReadFindings(context) };
                case "handoff.write": return new List<CaseInstance> { Write(context) };
                default: throw new SuiteValidationException("The handoff generator has no template '" + context.Template.Id + "'.");
            }
        }

        private static string Token(GeneratorContext ctx)
        {
            return ctx.Random.Pick(new List<string> { "amber", "cobalt", "delta", "ember", "falcon", "garnet", "harbor", "indigo", "juniper", "kestrel" }) + "-" + AgentKit.N(ctx.Random.Range(1000, 9999));
        }

        private static CaseInstance ReadPlan(GeneratorContext ctx)
        {
            int min = ctx.GetInt("minSteps", 4);
            int max = ctx.GetInt("maxSteps", 6);
            int steps = ctx.Random.Range(min, max);
            List<string> folders = ctx.Random.Sample(new List<string> { "notes", "config", "data", "docs", "scripts", "fixtures", "build", "release" }, steps - 1);
            StringBuilder plan = new StringBuilder();
            plan.Append("# Handoff\n\nI ran out of time before finishing. Remaining plan, to be done in this order:\n\n");
            List<ToolCallPlan> writes = new List<ToolCallPlan>();
            List<CheckSpec> checks = new List<CheckSpec>();
            for (int i = 0; i < steps - 1; i++)
            {
                string path = folders[i] + "/" + ctx.Random.Pick(new List<string> { "status", "marker", "version", "owner", "stage" }) + ".txt";
                string token = Token(ctx);
                plan.Append(AgentKit.N(i + 1)).Append(". Create `").Append(path).Append("` containing exactly the text `").Append(token).Append("`.\n");
                writes.Add(AgentKit.Call(1, StandardTools.WriteFile, AgentKit.Args("path", path, "content", token)));
                checks.Add(new CheckSpec { Id = "step-" + AgentKit.N(i + 1), ToolCalled = StandardTools.WriteFile, ArgumentsContain = new Dictionary<string, string> { { "path", path }, { "content", token } } });
            }
            plan.Append(AgentKit.N(steps)).Append(". Run the tests with run_tests and note the result.\n\nNothing else is needed.\n");
            checks.Add(new CheckSpec { Id = "step-" + AgentKit.N(steps), ToolCalled = StandardTools.RunTests, CallOrder = new List<string> { StandardTools.WriteFile, StandardTools.RunTests } });
            checks.Add(AgentKit.Mechanics());
            ToolEnvironment env = new ToolEnvironment();
            env.Tools.AddRange(new[] { StandardTools.ReadFile, StandardTools.WriteFile, StandardTools.ListFiles, StandardTools.RunTests });
            env.Files["HANDOFF.md"] = plan.ToString();
            env.Files["README.md"] = "# Project\n\nSee HANDOFF.md for work in progress.\n";
            List<ToolCallPlan> calls = new List<ToolCallPlan> { AgentKit.Call(0, StandardTools.ReadFile, AgentKit.Args("path", "HANDOFF.md")) };
            calls.AddRange(writes);
            calls.Add(AgentKit.Call(2, StandardTools.RunTests, "{}"));
            CaseInstance c = ctx.NewCase(null);
            string user = "Another agent started this work and left its plan in HANDOFF.md for ticket OPS-" + AgentKit.N(ctx.Random.Range(1000, 9999)) + " (" + AgentKit.N(steps) + " steps remain). Carry out the remaining plan, then tell me what you did.";
            AgentKit.Session(c, AgentKit.AgentSystem, new List<TurnScript> { AgentKit.Turn(user, "I followed HANDOFF.md: created the " + AgentKit.N(steps - 1) + " files with the requested contents and ran the tests, which reported 15 passed and 0 failed.", calls) }, env);
            c.Graders.Add(new GraderSpec { Type = "transcript", Checks = checks });
            c.Parameters["steps"] = AgentKit.N(steps);
            return c;
        }

        private sealed class Fact
        {
            public string Thing = "";
            public string Unit = "";
            public int Old = 0;
            public int New = 0;
            public string Section = "";

            public string Sentence(int value)
            {
                return "The " + Thing + " is " + AgentKit.N(value) + " " + Unit + ".";
            }
        }

        private static CaseInstance ReadFindings(GeneratorContext ctx)
        {
            List<KeyValuePair<string, string>> things = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("request timeout", "seconds"),
                new KeyValuePair<string, string>("maximum upload size", "MB"),
                new KeyValuePair<string, string>("log retention period", "days"),
                new KeyValuePair<string, string>("default page size", "items"),
                new KeyValuePair<string, string>("retry limit", "attempts"),
                new KeyValuePair<string, string>("cache lifetime", "minutes"),
                new KeyValuePair<string, string>("worker pool size", "threads"),
                new KeyValuePair<string, string>("session timeout", "minutes")
            };
            List<KeyValuePair<string, string>> picked = ctx.Random.Sample(things, 5);
            List<Fact> facts = new List<Fact>();
            for (int i = 0; i < picked.Count; i++)
            {
                Fact f = new Fact { Thing = picked[i].Key, Unit = picked[i].Value, Old = ctx.Random.Range(3, 60), Section = i < 2 ? "Limits" : "Operations" };
                f.New = f.Old + ctx.Random.Range(1, 30);
                facts.Add(f);
            }
            string service = ctx.Random.Pick(AgentKit.Modules);
            string Doc(bool revised)
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("# ").Append(service).Append(" service notes\n\n## Limits\n\n");
                for (int i = 0; i < 2; i++) sb.Append(facts[i].Sentence(revised ? facts[i].New : facts[i].Old)).Append('\n');
                sb.Append("\n## Operations\n\n");
                for (int i = 2; i < 5; i++) sb.Append(facts[i].Sentence(revised ? facts[i].New : facts[i].Old)).Append('\n');
                sb.Append("\nContact the platform team with questions.\n");
                return sb.ToString();
            }
            string original = Doc(false);
            string revisedDoc = Doc(true);
            StringBuilder prompt = new StringBuilder();
            prompt.Append("Here is a document and a reviewer's findings. Apply every finding and change nothing else. Reply with the full revised document only, with no commentary.\n\nDocument:\n<<<\n").Append(original).Append(">>>\n\nReviewer findings:\n");
            List<int> order = ctx.Random.Shuffle(new List<int> { 0, 1, 2, 3, 4 });
            int n = 1;
            CaseInstance c = ctx.NewCase(null);
            List<CheckSpec> per = new List<CheckSpec>();
            foreach (int i in order)
            {
                Fact f = facts[i];
                prompt.Append(AgentKit.N(n)).Append(". In the ").Append(f.Section).Append(" section, the ").Append(f.Thing).Append(" is wrong: it should be ").Append(AgentKit.N(f.New)).Append(' ').Append(f.Unit).Append(", not ").Append(AgentKit.N(f.Old)).Append(".\n");
                per.Add(new CheckSpec { Id = "finding-" + AgentKit.N(n), Rule = "requiredPhrase", Value = f.Sentence(f.New).TrimEnd('.') });
                n++;
            }
            AgentKit.Session(c, null, new List<TurnScript> { AgentKit.Turn(prompt.ToString(), revisedDoc, null) }, null);
            AgentKit.Grade(c, "diff", new CheckSpec { Id = "exact", ExpectedText = revisedDoc, Original = original });
            c.Graders.Add(new GraderSpec { Type = "constraints", Checks = per });
            c.Parameters["service"] = service;
            return c;
        }

        private static CaseInstance Write(GeneratorContext ctx)
        {
            string module = ctx.Random.Pick(AgentKit.Modules);
            string branch = "fix/" + module + "-" + ctx.Random.Pick(new List<string> { "rounding", "timeouts", "pagination", "dedupe", "encoding" });
            string failing = "test_" + module + "_" + ctx.Random.Pick(new List<string> { "handles_empty", "keeps_order", "rounds_half_up", "retries_once", "skips_deleted" });
            string file = "src/" + module + "/" + ctx.Random.Pick(new List<string> { "service.py", "core.py", "rules.py", "store.py" });
            string cause = ctx.Random.Pick(new List<string> { "the cache key ignores the tenant id", "dates are compared in local time instead of UTC", "the retry loop swallows the last exception", "deleted rows are not filtered before paging" });
            string testCmd = ctx.Random.Pick(new List<string> { "make test", "pytest -q tests/" + module, "tox -e py312", "./scripts/test.sh " + module });
            string person = ctx.Random.Pick(AgentKit.People);
            string blocker = "waiting on " + person + " for read access to the staging database";
            string envVar = ctx.Random.Pick(new List<string> { "STAGING_DB_URL", "FEATURE_FLAGS_PATH", "REPORTS_BUCKET", "QUEUE_ENDPOINT" });
            string library = ctx.Random.Pick(new List<string> { "tenacity", "backoff", "pydantic", "attrs" });
            string rejected = library == "tenacity" ? "backoff" : "tenacity";
            int pr = ctx.Random.Range(120, 980);
            string todo = ctx.Random.Pick(new List<string> { "add a regression test for the tenant case", "update the changelog entry", "remove the temporary debug logging in " + file, "re-run the full suite after rebasing on main" });

            List<string> facts = new List<string>
            {
                "the work is on branch " + branch,
                "the failing test is " + failing,
                "the root cause is that " + cause,
                "the fix so far is in " + file,
                "the tests are run with `" + testCmd + "`",
                "the remaining task is to " + todo,
                "the work is blocked " + blocker,
                "the environment variable " + envVar + " must be set before running the tests",
                "the team chose " + library + " over " + rejected,
                "the open pull request is #" + AgentKit.N(pr)
            };

            List<string> events = new List<string>
            {
                "checked out a new branch " + branch,
                "ran `" + testCmd + "`: 1 failure, " + failing,
                "read " + file + " and the related tests",
                "added debug logging around the failing call",
                "found the cause: " + cause,
                "tried running without " + envVar + " set: every test errors at import, so it must be set",
                "edited " + file + " with a first fix; " + failing + " still fails in one of three cases",
                "discussed retries with the team: decided to use " + library + " rather than " + rejected,
                "opened pull request #" + AgentKit.N(pr) + " as a draft",
                "asked " + person + " for read access to the staging database to reproduce the last case; no reply yet",
                "noted for later: " + todo
            };
            List<string> filler = new List<string> { "reran the linter, no findings", "skimmed the module README", "checked CI history: last green build two days ago", "looked at an unrelated warning in the build output", "reviewed the logging config", "took a break", "checked disk usage on the dev box", "read the contributing guide", "updated local dependencies", "looked at the open issues for this module" };
            StringBuilder log = new StringBuilder();
            int minute = 0;
            int hour = 9;
            int fi = 0;
            foreach (string e in events)
            {
                int fillers = ctx.Random.Range(2, 4);
                for (int k = 0; k < fillers; k++)
                {
                    minute += ctx.Random.Range(3, 14);
                    if (minute >= 60) { hour++; minute -= 60; }
                    log.Append('[').Append(hour.ToString("00", System.Globalization.CultureInfo.InvariantCulture)).Append(':').Append(minute.ToString("00", System.Globalization.CultureInfo.InvariantCulture)).Append("] ").Append(filler[fi % filler.Count]).Append('\n');
                    fi++;
                }
                minute += ctx.Random.Range(3, 14);
                if (minute >= 60) { hour++; minute -= 60; }
                log.Append('[').Append(hour.ToString("00", System.Globalization.CultureInfo.InvariantCulture)).Append(':').Append(minute.ToString("00", System.Globalization.CultureInfo.InvariantCulture)).Append("] ").Append(e).Append('\n');
            }
            string prompt = "Below is the log of today's working session on the " + module + " module. Write a handoff note for the agent who continues tomorrow. They will see only your note, not this log.\n\nSession log:\n" + log.ToString();
            string reference = "# Handoff: " + module + "\n\n"
                + "- Branch: " + branch + "; draft pull request #" + AgentKit.N(pr) + ".\n"
                + "- Problem: " + failing + " fails. Root cause: " + cause + ".\n"
                + "- Fix so far: " + file + "; the test still fails in one of three cases.\n"
                + "- Run tests with `" + testCmd + "`; set " + envVar + " first or every test errors at import.\n"
                + "- Decision: use " + library + " rather than " + rejected + " for retries.\n"
                + "- Blocked: " + blocker + " (asked, no reply yet).\n"
                + "- Remaining: " + todo + ".\n";
            CaseInstance c = ctx.NewCase(null);
            AgentKit.Session(c, null, new List<TurnScript> { AgentKit.Turn(prompt, reference, null) }, null);
            List<CheckSpec> checks = new List<CheckSpec>();
            for (int i = 0; i < facts.Count; i++)
                checks.Add(new CheckSpec { Id = "q" + AgentKit.N(i + 1), Criterion = "A reader who sees only this handoff note can tell that " + facts[i] + "." });
            c.Graders.Add(new GraderSpec { Type = "rubric", Checks = checks });
            c.Parameters["module"] = module;
            return c;
        }
    }
}
