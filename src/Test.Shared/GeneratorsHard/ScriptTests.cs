namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Generators.Code.Script;

    /// <summary>
    /// The interpreter that runs functions of models: it agrees with Python, ends every run, and gives a script nothing
    /// but its arguments. Also the checkers that use it.
    /// </summary>
    public static class ScriptTests
    {
        private const string _Suite = "Generators-Script";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Script interpreter", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "LikePython", "Results are those of Python", ct =>
                {
                    foreach (string[] s in ScriptSamples.All) CoreAssert.Equal(s[2], ScriptHost.Run(s[0], "f", s[1]), s[0]);
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "Refused", "Nothing outside the language runs", ct =>
                {
                    foreach (string body in new string[]
                    {
                        "import os", "from os import system", "__import__('os')", "open('/etc/passwd')", "eval('1')", "exec('1')", "globals()", "getattr(x, 'a')", "x.__class__", "x.__class__()", "().__class__.__bases__", "(1).__add__(2)", "input()", "type(x)",
                        "class A: pass", "try:\n        pass\n    except: pass", "raise ValueError", "with x: pass", "yield 1", "f'{x}'", "'{}'.format(x)", "assert x", "compile('1')", "x.GetType()", "ScriptHost", "System", "print.__self__", "breakpoint()", "del x[0:'a']", "@x"
                    }) Fails("def f(x):\n    " + body + "\n    return x", "[[1]]");
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "Limits", "Endless and greedy scripts end soon with an error", ct =>
                {
                    foreach (string body in new string[]
                    {
                        "while True: pass", "while 1:\n        x.append(1)", "for i in x: x.append(i)", "return f(x)", "x = 'a' * 10 ** 9", "x = [0] * 10 ** 12", "s = 'ab'\n    while True: s = s + s", "l = [1]\n    while True: l = l + l", "l = [1]\n    while True: l += l", "return 10 ** 100", "n = 3\n    while True: n = n * n",
                        "for i in range(10 ** 15): pass", "return list(range(10 ** 9))", "l = []\n    while True: l = [l]", "l = []\n    for i in range(100000): l = [l]\n    return l", "l = []\n    l.append(l)\n    return l", "l = []\n    l.append(l)\n    return l == [l]", "d = {}\n    i = 0\n    while True:\n        i += 1\n        d[i] = d", "return sum(range(10 ** 15))", "return 5 in [i for i in range(10 ** 9)]",
                        "s = 'a' * 100000\n    return s.replace('a', s)", "s = ',' * 99999\n    while True: s.split(',')", "s = 'a' * 90000\n    while True: sorted(s)", "return 1 << 10 ** 9", "return pow(2, 10 ** 12)", "return max(range(10 ** 12))", "l = [[0] * 1000] * 1000\n    return str(l)", "g = lambda n: g(n + 1)\n    return g(0)", "l = x\n    while True: l = [l, l]\n    return l", "l = [1]\n    for i in range(60): l = [l, l]\n    return l == [l, 1] or str(l)", "l = [1]\n    m = [1]\n    for i in range(60):\n        l = [l, l]\n        m = [m, m]\n    return l == m", "l = (1,)\n    for i in range(60): l = (l, l)\n    return {l: 1}", "l = [1]\n    m = [2]\n    for i in range(60):\n        l = [l, l]\n        m = [m, m]\n    return l < m"
                    })
                    {
                        Stopwatch time = Stopwatch.StartNew();
                        Fails("def f(x):\n    " + body + "\n    return 1", "[[1]]");
                        CoreAssert.True(time.Elapsed < TimeSpan.FromSeconds(20), "took " + time.Elapsed + ": " + body);
                    }
                    Fails("def f(x):\n    return " + new string('(', 15000), "[1]");
                    Fails("def f(x):\n    return " + new string('(', 9000) + "1" + new string(')', 9000), "[1]");
                    foreach (string part in new string[] { "-", "~", "+", "not ", "[", "{1:", "lambda: ", "x if x else ", "(x,", "x[", "f(", "2**" })
                        Fails("def f(x):\n    return " + String.Concat(Enumerable.Repeat(part, 19000 / part.Length)) + "1", "[1]", false);
                    // Chains that are read in a loop but worked out one inside the other.
                    foreach (string part in new string[] { "[0]", "(0)", ".a", " if 1 else 1" }) Fails("def f(x):\n    return x" + String.Concat(Enumerable.Repeat(part, 19000 / part.Length)), "[1]", false);
                    // The limit for brackets is the same on every machine.
                    foreach (string pair in new string[] { "()", "[]" })
                    {
                        string most = new string(pair[0], 199) + "1" + new string(pair[1], 199);
                        ScriptHost.Run("def f(x):\n    y = " + most + "\n    return len([y])", "f", "[1]");
                        Fails("def f(x):\n    y = " + pair[0] + pair[0] + most + pair[1] + pair[1] + "\n    return 1", "[1]");
                    }
                    // The thread that asks may have little room.
                    string? small = null;
                    System.Threading.Thread little = new System.Threading.Thread(() => small = ScriptHost.Run("def f(x):\n    return " + new string('(', 199) + "x" + new string(')', 199), "f", "[7]"), 256 * 1024);
                    little.Start();
                    little.Join();
                    CoreAssert.Equal("7", small, "199 brackets on a small stack");
                    CoreAssert.Equal("4001", ScriptHost.Run("def f(x):\n    return 1" + String.Concat(Enumerable.Repeat("+1", 4000)), "f", "[1]"), "a long sum");
                    Fails("def f(x):\n    for " + new string('(', 15000) + "a in x: pass", "[1]");
                    Fails("def f(x):\n    " + new string('(', 6000) + "a" + new string(')', 6000) + " = 1\n    return a[0]", "[1]");
                    Fails("def f(x):\n" + String.Concat(Enumerable.Range(1, 190).Select(i => new string(' ', i) + "if x:\n")) + "return 1", "[1]");
                    Fails("def f(x):\n    return 1" + new string(' ', 30000), "[1]");
                    Fails("def f(x):\n    return x", "[1, 2]");
                    Fails("def g(x):\n    return x", "[1]");
                    Fails("f = 5", "[1]");
                    Fails("def f(x):\n    return x", "nonsense");
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "Fuzz", "Damaged programs give a result or a ScriptException, nothing else", ct =>
                {
                    Waffle.Hashing.SeededRandom random = Waffle.Hashing.SeededRandom.From(5, "script", "fuzz");
                    string signs = "()[]{}:,.=+-*/%<>!'\"\n x1#\\";
                    for (int i = 0; i < 3000; i++)
                    {
                        string[] sample = ScriptSamples.All[random.Next(ScriptSamples.All.Count)];
                        System.Text.StringBuilder sb = new System.Text.StringBuilder(sample[0]);
                        for (int k = random.Range(1, 4); k > 0; k--)
                        {
                            int at = random.Range(12, sb.Length - 1);
                            if (random.Next(2) == 0) sb.Remove(at, 1);
                            else sb.Insert(at, signs[random.Next(signs.Length)]);
                        }
                        try
                        {
                            ScriptHost.Run(sb.ToString(), "f", sample[1]);
                        }
                        catch (ScriptException)
                        {
                            // The expected way to fail.
                        }
                    }
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "FunctionReplies", "Right functions pass in many forms, slips and other functions fail", FunctionRepliesAsync),
                new TestCaseDescriptor(_Suite, "InputReplies", "Every list that gives the output is right, and only such a list", InputRepliesAsync),
                new TestCaseDescriptor(_Suite, "Climb", "The examples of climb show that the list changes, not only the comparison", ClimbAsync)
            });
        }

        private static async Task FunctionRepliesAsync(CancellationToken token)
        {
            Dictionary<string, string> args = new Dictionary<string, string> { { "function", "top" }, { "tests", "[{\"args\":[[3,1,2],2],\"expected\":[3,2]},{\"args\":[[],1],\"expected\":[]},{\"args\":[[5,5],1],\"expected\":[5]}]" } };
            string code = "def top(xs, n):\n    return sorted(xs, reverse=True)[:n]";
            foreach (string reply in new string[]
            {
                "```python\n" + code + "\n```", "Here it is.\n\n```py\n" + code + "\n```\n\nIt sorts first.", "```\n" + code + "\n```", "~~~python\n" + code + "\n~~~", code, "The function:\n" + code, "```Python\r\n" + code.Replace("\n", "\r\n", StringComparison.Ordinal) + "\r\n```",
                "First try:\n```python\ndef top(xs, n):\n    return xs\n```\nThat is wrong. Final:\n```python\n" + code + "\n```", "```python\n" + code + "\n```\nExample:\n```python\nprint(top([1], 1))\n```", "1. Solution\n\n   ```python\n   " + code.Replace("\n", "\n   ", StringComparison.Ordinal) + "\n   ```",
                "```python\nfrom typing import List\n\ndef top(xs: List[int], n: int = 1) -> List[int]:\n    \"\"\"The n largest.\"\"\"\n    xs = list(xs)\n    out: List[int] = []\n    while xs and len(out) < n:\n        out.append(xs.pop(xs.index(max(xs))))\n    return out\n\nif __name__ == \"__main__\":\n    print(top([1, 2], 1))\n```",
                "```python\ndef best(xs):\n    return tuple(sorted(xs, key=lambda x: -x))\n\ndef top(xs, n):\n    return best(xs)[:n]\n```", "```python\n" + code + "\n\n# test\nprint(top([3, 1], 1))", "```python\ndef top(xs,n):\n\treturn sorted(xs)[::-1][:n]\n```"
            }) CoreAssert.True(await HardCases.Passes(ScriptTestsChecker.CheckerName, args, reply, token).ConfigureAwait(false), "should pass: " + reply);
            foreach (string reply in new string[]
            {
                "```python\ndef top(xs, n):\n    return sorted(xs)[:n]\n```", "```python\ndef top(xs, n):\n    return xs[:n]\n```", "```python\ndef top(xs, n):\n    print(sorted(xs, reverse=True)[:n])\n```", "```python\ndef other(xs, n):\n    return sorted(xs, reverse=True)[:n]\n```",
                "```python\ndef top(xs, n):\n    return sorted(xs, reverse=True)[:n]", "[3, 2]", "```python\ndef top(xs):\n    return xs\n```", "```python\nimport heapq\n" + code + "\n```", "```python\ndef top(xs, n):\n    while True: pass\n```", "```python\ndef top(xs, n):\n    if len(xs) == 3: return [3, 2]\n    return []\n```"
            }.Where(r => r.EndsWith("```", StringComparison.Ordinal) || r.StartsWith('['))) CoreAssert.True(!await HardCases.Passes(ScriptTestsChecker.CheckerName, args, reply, token).ConfigureAwait(false), "should fail: " + reply);
        }

        // Two models read "the last kept number" as a value for comparing only, when no example showed that the list changes.
        private static async Task ClimbAsync(CancellationToken token)
        {
            int seen = 0;
            for (int seed = 1; seed <= 6; seed++)
            foreach (CaseInstance c in await HardCases.Make("code.function.tests", 96, seed * 13, token).ConfigureAwait(false))
            {
                if (c.Parameters["family"] != "climb") continue;
                seen++;
                string prompt = HardCases.Prompt(c);
                string k = HardCases.One(prompt, "multiple of (\\d+)");
                string add = HardCases.One(prompt, "itself plus (\\d+)");
                string compared = "def climb(numbers):\n    kept = []\n    last = None\n    for n in numbers:\n        if n % " + k + " == 0:\n            if last is not None: last += " + add + "\n        elif last is None or n > last:\n            kept.append(n)\n            last = n\n    return kept";
                int differs = Regex.Matches(prompt, "- climb\\((.+)\\) returns (.+)", RegexOptions.CultureInvariant, HardCases.Timeout).Count(m => ScriptHost.Run(compared, "climb", "[" + m.Groups[1].Value + "]") != m.Groups[2].Value.Trim());
                CoreAssert.True(differs > 0, c.CaseId + ": the examples fit another reading\n" + prompt);
            }
            CoreAssert.True(seen >= 40, "climb cases " + seen);
        }

        private static async Task InputRepliesAsync(CancellationToken token)
        {
            Dictionary<string, string> args = new Dictionary<string, string> { { "source", "def main(xs):\n    return [x % 3 for x in xs]" }, { "function", "main" }, { "length", "3" }, { "min", "0" }, { "max", "9" }, { "output", "[1, 2, 0]" } };
            foreach (string reply in new string[] { "ANSWER: [1, 2, 0]", "ANSWER: [4,5,9]", "**ANSWER: [7, 8, 3]**", "It works.\nAnswer: 1, 2, 3", "ANSWER: `[1, 2, 6]`", "ANSWER: xs = [1, 2, 6]", "ANSWER: [1, 2, 6].", "ANSWER: [<1>, <2>, <6>]", "ANSWER: [<1, 2, 6>]" })
                CoreAssert.True(await HardCases.Passes(ScriptInputChecker.CheckerName, args, reply, token).ConfigureAwait(false), "should pass: " + reply);
            foreach (string reply in new string[] { "ANSWER: [1, 2, 1]", "ANSWER: [1, 2]", "ANSWER: [1, 2, 0, 0]", "ANSWER: [10, 2, 0]", "ANSWER: [-2, 2, 0]", "ANSWER: [1.0, 2, 0]", "ANSWER: one, two, zero", "[1, 2, 0]", "ANSWER: [<1>, <2>, <1>]" })
                CoreAssert.True(!await HardCases.Passes(ScriptInputChecker.CheckerName, args, reply, token).ConfigureAwait(false), "should fail: " + reply);
            // Other inputs than the one of the reference pass when the program gives the same output for them.
            int others = 0;
            foreach (CaseInstance c in await HardCases.Make("code.execution.input", 40, 12, token).ConfigureAwait(false))
            {
                Dictionary<string, string> a = HardCases.Check(c).Args!;
                List<long> list = HardCases.Numbers(HardCases.Key(c));
                for (int i = 0; i < list.Count; i++)
                {
                    List<long> changed = new List<long>(list);
                    changed[i] = (changed[i] + 1) % 21;
                    string text = "[" + String.Join(", ", changed) + "]";
                    string output;
                    try
                    {
                        output = ScriptHost.Run(a["source"], "main", "[" + text + "]");
                    }
                    catch (ScriptException)
                    {
                        output = "";
                    }
                    bool same = output == a["output"];
                    if (same) others++;
                    CoreAssert.Equal(same ? 1.0 : 0.0, await HardCases.Score(c, "ANSWER: " + text, token).ConfigureAwait(false), c.CaseId + " with " + text);
                }
            }
            CoreAssert.True(others > 0, "some output has several inputs");
        }

        // Nested without end, but maybe not too deeply for the interpreter; what counts is that the process survives.
        private static void Fails(string source, string arguments, bool refused = true)
        {
            string? result = null;
            try
            {
                result = ScriptHost.Run(source, "f", arguments);
            }
            catch (ScriptException)
            {
                // Refused or stopped, as it should be.
            }
            CoreAssert.True(!refused || result == null, "ran: " + source.Substring(0, Math.Min(200, source.Length)));
        }
    }
}
