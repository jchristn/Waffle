namespace Test.Shared.GeneratorsTalk
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Runs the small functions of consistency.paraphrase.complex line by line: assignments, if, elif and else in one loop.
    /// </summary>
    internal static class MiniPython
    {
        internal static int Run(string text)
        {
            string code = TalkCases.Find(text, @"```python\n([\s\S]+?)\n```").Groups[1].Value;
            List<int> values = TalkCases.One(text, @"`\w+\(\[([\d, ]+)\]\)`").Split(',').Select(v => Int32.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            List<string> lines = code.Split('\n').ToList();
            int start = lines.FindIndex(l => l.Contains("for x in values", StringComparison.Ordinal));
            Dictionary<string, int> memory = new Dictionary<string, int>(StringComparer.Ordinal) { { "total", 0 }, { "previous", 0 } };
            foreach (int x in values)
            {
                memory["x"] = x;
                // Whether the block of the current condition runs, and whether one of its chain did before.
                bool runs = true;
                bool taken = false;
                foreach (string line in lines.Skip(start + 1).Take(lines.Count - start - 2))
                {
                    string s = line.Trim();
                    bool inside = line.StartsWith("            ", StringComparison.Ordinal);
                    if (!inside)
                    {
                        if (s.StartsWith("if ", StringComparison.Ordinal)) taken = false;
                        if (s.EndsWith(':'))
                        {
                            runs = !taken && (s == "else:" || True(s, memory));
                            taken |= runs;
                            continue;
                        }
                        Assign(s, memory);
                        continue;
                    }
                    if (!runs) continue;
                    if (s.StartsWith("return ", StringComparison.Ordinal)) return Value(s.Substring(7), memory);
                    Assign(s, memory);
                }
            }
            return memory["total"];
        }

        private static bool True(string condition, Dictionary<string, int> memory)
        {
            Match m = TalkCases.Find(condition, @"x % (\d+) == 0");
            if (m.Success) return memory["x"] % TalkCases.Int(m, 1) == 0;
            m = TalkCases.Find(condition, @"(\w+) > (\d+):");
            return memory[m.Groups[1].Value] > TalkCases.Int(m, 2);
        }

        private static void Assign(string line, Dictionary<string, int> memory)
        {
            Match m = TalkCases.Find(line, @"^(\w+) ([-+]?)= (.+)$");
            int value = Value(m.Groups[3].Value, memory);
            string name = m.Groups[1].Value;
            memory[name] = m.Groups[2].Value == "+" ? memory[name] + value : m.Groups[2].Value == "-" ? memory[name] - value : value;
        }

        private static int Value(string text, Dictionary<string, int> memory)
        {
            string[] parts = text.Split(' ');
            int left = Int32.TryParse(parts[0], out int n) ? n : memory[parts[0]];
            if (parts.Length < 3) return left;
            int right = Int32.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture);
            return parts[1] == "*" ? left * right : left - right;
        }
    }
}
