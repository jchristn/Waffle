namespace Waffle.Generators.Tools.Calls
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Hashing;

    /// <summary>
    /// What the templates about calls share. Thread safe (stateless).
    /// </summary>
    internal static class CallsKit
    {
        internal const string Text = "{\"type\":\"string\"}";

        // A tool with text parameters. Those that end in a question mark are optional.
        internal static void Tool(ToolEnvironment env, string name, string description, params string[] parameters)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(description);
            ArgumentNullException.ThrowIfNull(parameters);
            string properties = String.Join(",", parameters.Select(p => "\"" + p.TrimEnd('?') + "\":" + Text));
            string required = String.Join(",", parameters.Where(p => !p.EndsWith('?')).Select(p => "\"" + p + "\""));
            env.CustomTools.Add(AgentKit.Custom(name, description, "{\"type\":\"object\",\"properties\":{" + properties + "},\"required\":[" + required + "]}"));
        }

        // Different codes such as K-203, none of which is part of another one.
        internal static List<string> Codes(SeededRandom random, string letter, int count)
        {
            ArgumentNullException.ThrowIfNull(random);
            ArgumentNullException.ThrowIfNull(letter);
            ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
            return random.Sample(Enumerable.Range(201, 750).ToList(), count).Select(n => letter + "-" + AgentKit.N(n)).ToList();
        }

        internal static string Join(IReadOnlyList<string> values)
        {
            ArgumentNullException.ThrowIfNull(values);
            return values.Count < 2 ? String.Concat(values) : String.Join(", ", values.Take(values.Count - 1)) + " and " + values[values.Count - 1];
        }

        internal static CheckSpec Checker(string id, string checker, params string[] pairs)
        {
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(checker);
            ArgumentNullException.ThrowIfNull(pairs);
            CheckSpec ret = new CheckSpec { Id = id, Checker = checker, Args = new Dictionary<string, string>() };
            for (int i = 0; i + 1 < pairs.Length; i += 2) ret.Args[pairs[i]] = pairs[i + 1];
            return ret;
        }

        internal static CheckSpec Line(string id, string tag, string kind, string expected, string? options)
        {
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(tag);
            ArgumentNullException.ThrowIfNull(kind);
            ArgumentNullException.ThrowIfNull(expected);
            CheckSpec ret = LevelKit.Answer(id, kind, expected, options);
            ret.Args!["tag"] = tag;
            return ret;
        }

        // A second look at a record is no mistake, so this is shown and not graded.
        internal static void Mechanics(CaseInstance c)
        {
            ArgumentNullException.ThrowIfNull(c);
            CheckSpec ret = AgentKit.Mechanics();
            ret.Required = false;
            AgentKit.Grade(c, "transcript", ret);
        }
    }
}
