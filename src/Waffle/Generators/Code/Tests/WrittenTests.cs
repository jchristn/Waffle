namespace Waffle.Generators.Code.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.Code.Script;

    /// <summary>
    /// Reads the tests that a model wrote, one per line, such as climb([1, 2]) == [1, 2], with or without assert, a message
    /// and a comment, and runs them on a function in the interpreter for scripts. Thread safe (stateless).
    /// </summary>
    internal static class WrittenTests
    {
        private const string _Probe = "waffle_test";

        /// <summary>
        /// The expressions of the tests in the last code block that calls the function, or in the reply itself when it has no
        /// block. Lines that hold something else are left out, as are the heads of test functions.
        /// </summary>
        internal static List<string> Read(string reply, string function)
        {
            string text = (reply ?? "").Replace("\r\n", "\n", StringComparison.Ordinal);
            string call = function + "(";
            List<List<string>> blocks = new List<List<string>>();
            List<string> outside = new List<string>();
            List<string>? open = null;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("```", StringComparison.Ordinal) || line.StartsWith("~~~", StringComparison.Ordinal))
                {
                    if (open == null) blocks.Add(open = new List<string>());
                    else open = null;
                    continue;
                }
                (open ?? outside).Add(line);
            }
            List<string>? found = blocks.LastOrDefault(b => b.Any(l => l.Contains(call, StringComparison.Ordinal) && !l.StartsWith("def ", StringComparison.Ordinal)));
            if (found == null && blocks.Count > 0) return new List<string>();
            List<string> ret = new List<string>();
            foreach (string line in found ?? outside)
            {
                string rest = found == null ? line.TrimStart('-', '*', ' ').Trim('`') : line;
                bool asserted = rest.StartsWith("assert ", StringComparison.Ordinal) || rest.StartsWith("assert(", StringComparison.Ordinal);
                if (asserted) rest = rest.Substring(6).Trim();
                bool negated = asserted && rest.StartsWith("not " + call, StringComparison.Ordinal);
                if (!rest.StartsWith(call, StringComparison.Ordinal) && !negated && !(asserted && rest.Contains(call, StringComparison.Ordinal))) continue;
                ret.Add(Expression(rest));
            }
            return ret;
        }

        /// <summary>
        /// Whether a line calls the function exactly once.
        /// </summary>
        internal static bool Single(string expression, string function)
        {
            int count = 0;
            foreach (string part in Outside(expression).Split(function + "(").SkipLast(1))
            {
                if (part.Length < 1 || !(Char.IsLetterOrDigit(part[^1]) || part[^1] == '_')) count++;
            }
            return count == 1;
        }

        /// <summary>
        /// Runs one test. Null when it passes, or why it does not.
        /// </summary>
        internal static string? Run(string program, string expression)
        {
            try
            {
                object? value = ScriptHost.Call(ScriptParser.Parse(program + "\ndef " + _Probe + "():\n    return True if (" + expression + ") else False\n"), _Probe, new List<object?>());
                return value is bool b && b ? null : "does not hold";
            }
            catch (ScriptException e)
            {
                return e.Message;
            }
        }

        // The line without a comment and without the message of an assert.
        private static string Expression(string line)
        {
            string flat = Outside(line);
            int depth = 0;
            for (int i = 0; i < flat.Length; i++)
            {
                if (flat[i] == '#') return Expression(line.Substring(0, i).TrimEnd());
                if ("([{".Contains(flat[i], StringComparison.Ordinal)) depth++;
                if (")]}".Contains(flat[i], StringComparison.Ordinal)) depth--;
                if (flat[i] == ',' && depth == 0) return line.Substring(0, i).TrimEnd();
            }
            return line.TrimEnd(';', ' ');
        }

        // The line with the contents of its texts blanked, at the same positions.
        private static string Outside(string line)
        {
            char[] ret = line.ToCharArray();
            char quote = '\0';
            for (int i = 0; i < ret.Length; i++)
            {
                if (quote == '\0')
                {
                    if (ret[i] == '\'' || ret[i] == '"') quote = ret[i];
                    continue;
                }
                if (ret[i] == '\\' && i + 1 < ret.Length) ret[i++] = ' ';
                else if (ret[i] == quote)
                {
                    quote = '\0';
                    continue;
                }
                ret[i] = ' ';
            }
            return new string(ret);
        }
    }
}
