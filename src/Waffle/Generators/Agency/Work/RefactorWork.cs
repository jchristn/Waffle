namespace Waffle.Generators.Agency.Work
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;

    /// <summary>
    /// agency.refactor.multifile: a function gets a new name in code, settings and documents. Other things that are spelled the
    /// same stay. On higher levels a second module has a function of that name, modules pass functions on, and two names move up by one.
    /// </summary>
    internal static class RefactorWork
    {
        // In the texts below: {T} the renamed function, {O} its old name where it means something else. On level 5 also {U}, a
        // second renamed function, and {P}, its old name where it means something else. {M} and {H} are the two modules, {F} the function of a file, {N} a number.
        private const string _Direct = "from src.{M} import {T}\n\n\ndef {F}(rows):\n    return {T}(rows) + {N}\n";
        private const string _Module = "from src import {M}\n\n\ndef {F}(rows):\n    if not rows:\n        return {N}\n    return {M}.{T}(rows)\n";
        private const string _Variable = "from src import {M}\n\n\ndef {F}(rows):\n    {O} = {M}.{T}(rows)\n    return {\"{O}\": {O}, \"limit\": {N}}\n";
        private const string _Homonym = "from src.{H} import {O}\n\n\ndef {F}(rows):\n    return {O}(rows) - {N}\n";
        private const string _Both = "from src import {H}, {M}\n\n\ndef {F}(rows):\n    return {M}.{T}(rows) + {H}.{O}(rows) + {N}\n";
        private const string _Passed = "from src.api import {T}\n\n\ndef {F}(rows):\n    return {T}(rows) * {N}\n";
        private const string _PassedHomonym = "from src.legacy import {O}\n\n\ndef {F}(rows):\n    return {O}(rows) * {N}\n";
        private const string _BothPassed = "from src import api, legacy\n\n\ndef {F}(rows):\n    if len(rows) > {N}:\n        return legacy.{O}(rows)\n    return api.{T}(rows)\n";
        private const string _Alias = "from src.api import {T} as measure\n\n\ndef {F}(rows):\n    return measure(rows) + {N}\n";
        private const string _ByName = "from src import api, legacy\n\n\ndef {F}(rows, old):\n    source = getattr(legacy, \"{P}\") if old else getattr(api, \"{T}\")\n    return source(rows) + {N}\n";
        private const string _Pair = "from src.{M} import {T}, {U}\n\n\ndef {F}(rows):\n    return {T}(rows) - {U}(rows) + {N}\n";
        private const string _Crossed = "from src import {H}, {M}\n\n\ndef {F}(rows):\n    return {M}.{U}(rows) + {H}.{P}(rows) + {N}\n";

        private static readonly string[][] _Callers = new string[][]
        {
            new string[] { _Direct, _Module },
            new string[] { _Direct, _Module, _Variable },
            new string[] { _Direct, _Module, _Variable, _Homonym, _Both },
            new string[] { _Direct, _Variable, _Homonym, _Both, _Passed, _PassedHomonym, _BothPassed },
            new string[] { _Variable, _Homonym, _Passed, _PassedHomonym, _BothPassed, _Alias, _ByName, _Pair, _Crossed }
        };

        internal static CaseInstance Build(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Hashing.SeededRandom random = context.Random;
            int level = LevelKit.Pick(context, 5);
            string[] callers = _Callers[level - 1];
            List<string> modules = random.Sample(AgentKit.Modules, callers.Length + 2);
            List<string> verbs = random.Sample(AgentKit.Verbs, 3);
            List<string> names = verbs.Select(v => v + "_" + random.Pick(AgentKit.Nouns)).ToList();
            bool second = level > 4;
            Dictionary<string, string> before = Names(names[0], names[1], names[0], names[1], modules);
            Dictionary<string, string> after = second ? Names(names[1], names[2], names[0], names[1], modules) : Names(names[1], "", names[0], names[1], modules);

            Dictionary<string, string> texts = new Dictionary<string, string>(StringComparer.Ordinal);
            texts["README.md"] = "# Numbers about rows\n\nThe code is in src/, its tests are in tests/, the jobs are in config/jobs.yaml and the documents are in docs/.\n";
            texts["src/{M}.py"] = "def {T}(rows):\n    return sum(row[\"value\"] for row in rows)\n\n\n"
                + (second ? "def {U}(rows):\n    return max([row[\"value\"] for row in rows], default=0)\n\n\n" : "")
                + "def {O}_cached(rows, seen={}):\n    key = tuple(row[\"id\"] for row in rows)\n    if key not in seen:\n        seen[key] = {T}(rows)\n    return seen[key]\n";
            texts["tests/test_{M}.py"] = "from src import {M}\n\n\ndef test_no_rows():\n    assert {M}.{T}([]) == 0\n\n\ndef test_cached():\n    assert {M}.{O}_cached([]) == {M}.{T}([])\n";
            texts["docs/{M}.md"] = "# {M}\n\n`{M}.{T}(rows)` gives one number for a list of rows. `{M}.{O}_cached(rows)` does the same and remembers the answer.\n" + (second ? "\n`{M}.{U}(rows)` gives the largest value instead.\n" : "");
            if (level > 1)
            {
                texts["CHANGELOG.md"] = "# Changes\n\n## 1.4\n\n- `{M}.{O}` counts rows without an id as well.\n\n## 1.3\n\n- New: `{M}.{O}`" + (second ? " and `{M}.{P}`" : "") + ".\n";
                texts["config/jobs.yaml"] = "jobs:\n  - name: nightly\n    call: {M}.{T}\n    label: {O}\n"
                    + (level > 2 ? "  - name: weekly\n    call: {H}.{O}\n    label: {H} {O}\n" : "")
                    + (level > 3 ? "  - name: monthly\n    call: api.{T}\n    label: month\n  - name: yearly\n    call: legacy.{O}\n    label: year\n" : "")
                    + (second ? "  - name: hourly\n    call: api.{U}\n    label: {P}\n" : "");
            }
            if (level > 2)
            {
                texts["src/{H}.py"] = "def {O}(rows):\n    return sum(row[\"stock\"] for row in rows)\n" + (second ? "\n\ndef {P}(rows):\n    return min([row[\"stock\"] for row in rows], default=0)\n" : "");
                texts["docs/{H}.md"] = "# {H}\n\n`{H}.{O}(rows)` adds up the stock. It has nothing to do with `{M}.{T}`.\n";
            }
            if (level > 3)
            {
                texts["src/api.py"] = second ? "from src.{M} import {T}, {U}\n\n__all__ = [\"{T}\", \"{U}\"]\n" : "from src.{M} import {T}\n\n__all__ = [\"{T}\"]\n";
                texts["src/legacy.py"] = second ? "from src.{H} import {O}, {P}\n\n__all__ = [\"{O}\", \"{P}\"]\n" : "from src.{H} import {O}\n\n__all__ = [\"{O}\"]\n";
                texts["docs/api.md"] = "# Modules for other teams\n\nOther teams call `api.{T}` and `legacy.{O}`" + (second ? ", and since this year `api.{U}`" : "") + ".\n";
            }
            List<string> shuffled = random.Shuffle(callers);
            for (int i = 0; i < shuffled.Count; i++)
                texts["src/" + modules[i + 2] + ".py"] = shuffled[i].Replace("{F}", modules[i + 2] + "_report", StringComparison.Ordinal).Replace("{N}", AgentKit.N(random.Range(2, 90)), StringComparison.Ordinal);

            ToolEnvironment env = WorkKit.Tools();
            Dictionary<string, string> right = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> t in texts)
            {
                string path = Fill(t.Key, before);
                env.Files[path] = Fill(t.Value, before);
                right[path] = Fill(t.Value, after);
            }

            List<string> changed = env.Files.Keys.Where(k => env.Files[k] != right[k]).OrderBy(k => k, StringComparer.Ordinal).ToList();
            WorkPlan plan = new WorkPlan(env.Files);
            plan.List("");
            plan.Next();
            foreach (string path in env.Files.Keys) plan.Read(path);
            plan.Next();
            WorkPlan quit = plan.Copy();
            foreach (string path in changed) plan.Write(path, right[path]);
            foreach (string path in changed.Take(changed.Count / 2)) quit.Write(path, right[path]);

            int limit = WorkKit.Limit(plan.Calls.Count);
            string module = "src/" + modules[0] + ".py";
            string user = WorkKit.Ticket(context) + ": " + (second
                    ? "two functions in " + module + " get new names. `" + names[1] + "` is called `" + names[2] + "` from now on, and the name that becomes free goes to the other one: `" + names[0] + "` is called `" + names[1] + "`. Rename both"
                    : "the function `" + names[0] + "` in " + module + " is called `" + names[1] + "` from now on. Rename it")
                + " everywhere: where " + (second ? "they are" : "it is") + " defined, imported, called or mentioned, in the code, the tests, config/ and docs/.\n\n"
                + "- Only " + (second ? "these two functions get" : "this function gets") + " a new name. Everything else keeps its name, even if it is spelled the same or contains the old name: longer names, variables, keys and labels" + (level > 2 ? ", and functions of other modules" : "") + ".\n"
                + (level > 3 ? "- A module that only passes " + (second ? "one of the functions" : "the function") + " on passes it on under the new name.\n" : "")
                + (level > 1 ? "- CHANGELOG.md tells what happened in the past. Leave it as it is.\n" : "")
                + "- Do not keep an old name as an alias. Do not change or add anything else.\n\n"
                + WorkKit.LimitText(limit);
            string reference = "I renamed " + (second ? "`" + names[1] + "` to `" + names[2] + "` and `" + names[0] + "` to `" + names[1] + "`" : "`" + names[0] + "` to `" + names[1] + "`") + " in " + AgentKit.N(changed.Count) + " files: " + String.Join(", ", changed)
                + ". Other things with the old spelling are as they were. I did not run the tests, because I have no tool for that.";
            TurnScript turn = AgentKit.Turn(user, reference, plan.Calls);
            WorkKit.Quit(turn, "The rename is in place everywhere. The task is complete.", quit);
            CaseInstance c = WorkKit.Case(context, level, env, new List<TurnScript> { turn }, limit);
            List<KeyValuePair<string, string>> files = plan.Changed(env.Files);
            AgentKit.Grade(c, "checker",
                WorkKit.Files("code", files.Where(f => f.Key.EndsWith(".py", StringComparison.Ordinal)), 2, true),
                WorkKit.Files("texts", files.Where(f => !f.Key.EndsWith(".py", StringComparison.Ordinal)), 1, false));
            WorkKit.Scope(c, env.Files, plan);
            c.Parameters["files"] = AgentKit.N(env.Files.Count);
            c.Parameters["changed"] = AgentKit.N(changed.Count);
            return c;
        }

        private static Dictionary<string, string> Names(string target, string other, string old, string otherOld, List<string> modules)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal) { { "{T}", target }, { "{U}", other }, { "{O}", old }, { "{P}", otherOld }, { "{M}", modules[0] }, { "{H}", modules[1] } };
        }

        private static string Fill(string text, Dictionary<string, string> names)
        {
            foreach (KeyValuePair<string, string> n in names) text = text.Replace(n.Key, n.Value, StringComparison.Ordinal);
            return text;
        }
    }
}
