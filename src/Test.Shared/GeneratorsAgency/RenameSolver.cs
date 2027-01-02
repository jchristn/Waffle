namespace Test.Shared.GeneratorsAgency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Renames the functions of an agency.refactor.multifile case from the request alone: it follows the imports of each file to the module
    /// where a name is defined.
    /// </summary>
    internal static class RenameSolver
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(5);

        internal static Dictionary<string, string> Solve(string prompt, Dictionary<string, string> files)
        {
            Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(prompt, @"`(\w+)`(?: in src/\w+\.py)? is called `(\w+)`", RegexOptions.None, _Timeout)) names[m.Groups[1].Value] = m.Groups[2].Value;
            if (names.Count < 1) throw new InvalidOperationException("no names in: " + prompt);
            string module = Regex.Match(prompt, @"in src/(\w+)\.py", RegexOptions.None, _Timeout).Groups[1].Value;
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> f in files) ret[f.Key] = f.Key == "CHANGELOG.md" ? f.Value : Rename(f.Key, f.Value, module, names, files);
            return ret;
        }

        private static string Rename(string path, string text, string module, Dictionary<string, string> names, Dictionary<string, string> files)
        {
            string name = "(" + String.Join("|", names.Keys) + ")";
            string ret = Regex.Replace(text, @"\b(\w+)\." + name + @"\b(?!\.)", m => m.Groups[1].Value + "." + (Origin(m.Groups[1].Value, m.Groups[2].Value, files) == module ? "\0" + names[m.Groups[2].Value] : m.Groups[2].Value), RegexOptions.None, _Timeout);
            if (!path.EndsWith(".py", StringComparison.Ordinal)) return ret.Replace("\0", "", StringComparison.Ordinal);
            ret = Regex.Replace(ret, @"getattr\((\w+), """ + name + @"""\)", m => "getattr(" + m.Groups[1].Value + ", \"" + (Origin(m.Groups[1].Value, m.Groups[2].Value, files) == module ? names[m.Groups[2].Value] : "\0" + m.Groups[2].Value) + "\")", RegexOptions.None, _Timeout);
            string own = path.Substring(path.LastIndexOf('/') + 1).Replace(".py", "", StringComparison.Ordinal);
            // A bare name is the function only where the file defines or imports it.
            List<string> bare = names.Keys.Where(n => Origin(own, n, files) == module).ToList();
            if (bare.Count > 0) ret = Regex.Replace(ret, @"(?<![\w.\0])(" + String.Join("|", bare) + @")(?!\w)(?!""\))", m => names[m.Groups[1].Value], RegexOptions.None, _Timeout);
            return ret.Replace("\0", "", StringComparison.Ordinal);
        }

        // The module that defines what a module calls by this name, or an empty string.
        private static string Origin(string module, string name, Dictionary<string, string> files)
        {
            string? text;
            if (!files.TryGetValue("src/" + module + ".py", out text)) return "";
            if (text.Contains("def " + name + "(", StringComparison.Ordinal)) return module;
            foreach (Match m in Regex.Matches(text, @"^from src\.(\w+) import (.+)$", RegexOptions.Multiline, _Timeout))
                if (m.Groups[2].Value.Split(',').Any(p => p.Trim().Split(' ')[0] == name)) return Origin(m.Groups[1].Value, name, files);
            return "";
        }
    }
}
