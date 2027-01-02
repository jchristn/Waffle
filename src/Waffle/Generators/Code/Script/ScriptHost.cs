namespace Waffle.Generators.Code.Script
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;

    /// <summary>
    /// Runs a function of a script, a small part of Python, over given arguments. The script is interpreted inside strict
    /// limits and can reach nothing but its arguments, so it may come from a model. Thread safe (stateless).
    /// </summary>
    public static class ScriptHost
    {
        /// <summary>
        /// Most steps of one run. The limit does not depend on the speed of the machine.
        /// </summary>
        public const int MaxWork = 3000000;

        private static readonly Regex _Fence = new Regex(@"^[ \t]*(?:```|~~~)[^\n]*\n(?<code>.*?)(?:^[ \t]*(?:```|~~~)|\z)", RegexOptions.Singleline | RegexOptions.Multiline | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

        /// <summary>
        /// Run a function.
        /// </summary>
        /// <param name="source">The script. Not null.</param>
        /// <param name="function">Name of the function. Not null.</param>
        /// <param name="argumentsJson">The arguments as a JSON array. Not null.</param>
        /// <returns>The result as Python writes it, for example [1, 'a', True].</returns>
        /// <exception cref="ScriptException">The script is outside the language, fails or reaches a limit.</exception>
        public static string Run(string source, string function, string argumentsJson)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(function);
            ArgumentNullException.ThrowIfNull(argumentsJson);
            return ScriptValues.Text(Call(ScriptParser.Parse(source), function, Arguments(argumentsJson)), true);
        }

        internal static object? Call(List<ScriptNode> program, string function, List<object?> arguments)
        {
            return Roomy(() => new ScriptInterpreter(MaxWork).Run(program, function, arguments));
        }

        // A thread of its own has the same room for what is nested everywhere, and the thread of the caller may have little.
        internal static T Roomy<T>(Func<T> work)
        {
            T? ret = default;
            ScriptException? problem = null;
            Thread thread = new Thread(() =>
            {
                try
                {
                    ret = work();
                }
                catch (ScriptException e)
                {
                    problem = e;
                }
            }, 16 * 1024 * 1024);
            thread.IsBackground = true;
            thread.Start();
            thread.Join();
            return problem == null ? ret! : throw new ScriptException(problem.Message, problem);
        }

        internal static List<object?> Arguments(string json)
        {
            try
            {
                return Read(json) as List<object?> ?? throw new ScriptException("the arguments are not a list");
            }
            catch (JsonException e)
            {
                throw new ScriptException("the arguments are not JSON", e);
            }
        }

        internal static object? Read(string json)
        {
            using (JsonDocument document = JsonDocument.Parse(json)) return Read(document.RootElement);
        }

        private static object? Read(JsonElement e)
        {
            long n;
            switch (e.ValueKind)
            {
                case JsonValueKind.Array: return e.EnumerateArray().Select(Read).ToList();
                case JsonValueKind.String: return e.GetString();
                case JsonValueKind.True: return true;
                case JsonValueKind.False: return false;
                case JsonValueKind.Number: return e.TryGetInt64(out n) ? (object?)n : e.GetDouble();
                case JsonValueKind.Object:
                    ScriptDict ret = new ScriptDict(false);
                    foreach (JsonProperty p in e.EnumerateObject()) ret.Set(p.Name, Read(p.Value));
                    return ret;
                default: return null;
            }
        }

        // The program of a reply: the last code block that defines the function, or the reply itself when it has no block.
        internal static string? Find(string reply, string function)
        {
            string text = reply.Replace("\r\n", "\n", StringComparison.Ordinal);
            string define = "def " + function + "(";
            List<string> blocks = _Fence.Matches(text).Select(m => m.Groups["code"].Value).ToList();
            string? block = blocks.LastOrDefault(b => b.Contains(define, StringComparison.Ordinal));
            if (block != null || blocks.Count > 0) return block == null ? null : Outdent(block);
            int at = text.IndexOf(define, StringComparison.Ordinal);
            return at < 0 ? null : text.Substring(at);
        }

        // A block inside a list item is indented as a whole.
        private static string Outdent(string code)
        {
            string[] lines = code.Split('\n');
            int least = lines.Where(l => l.Trim().Length > 0).Select(l => l.Length - l.TrimStart(' ').Length).DefaultIfEmpty(0).Min();
            return String.Join("\n", lines.Select(l => l.Length >= least ? l.Substring(least) : l.Trim()));
        }
    }
}
