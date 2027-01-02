namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Execution;

    /// <summary>
    /// Finds generator mistakes that leak into the text a model sees: .NET type names (an object formatted with
    /// ToString) and unexpanded {{placeholders}}. The self-test fails any case that has one.
    /// </summary>
    public static class CaseTextLint
    {
        private static readonly Regex _TypeName = new Regex(@"System\.[A-Z][A-Za-z]+\.[A-Z]|`\d+\[|Waffle\.[A-Z][A-Za-z]+\.[A-Z]", RegexOptions.CultureInvariant);
        private static readonly Regex _Placeholder = new Regex(@"\{\{\s*[A-Za-z_][A-Za-z0-9_]*\s*\}\}", RegexOptions.CultureInvariant);

        /// <summary>
        /// Problems in the model-visible text of a case: system prompts, user turns, reference texts, tool files,
        /// scripted tool results and the texts of tool actions.
        /// </summary>
        /// <param name="testCase">Case. Not null.</param>
        /// <returns>One message per problem; empty when the text is clean.</returns>
        /// <exception cref="ArgumentNullException">Case is null.</exception>
        public static List<string> Check(CaseInstance testCase)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            List<string> problems = new List<string>();
            for (int s = 0; s < testCase.Sessions.Count; s++)
            {
                SessionScript session = testCase.Sessions[s];
                Scan(problems, "session " + s + " system prompt", session.System);
                for (int t = 0; t < session.Turns.Count; t++)
                {
                    foreach (TurnScript form in TurnPicker.Forms(session.Turns[t]))
                    {
                        Scan(problems, "session " + s + " turn " + t + " prompt", form.User);
                        Scan(problems, "session " + s + " turn " + t + " reference", form.Reference.Text);
                    }
                }
                if (session.Tools != null)
                {
                    foreach (KeyValuePair<string, string> f in session.Tools.Files) Scan(problems, "file " + f.Key, f.Value);
                    foreach (ScriptedToolResult r in session.Tools.Scripted) Scan(problems, "scripted result of " + r.Tool, r.Result);
                    foreach (ToolAction a in session.Tools.Actions)
                    {
                        Scan(problems, "action of " + a.Tool, a.Success);
                        foreach (ToolRule r in a.Rules) Scan(problems, "rule of " + a.Tool, r.Message);
                    }
                }
            }
            return problems;
        }

        private static void Scan(List<string> problems, string where, string? text)
        {
            if (String.IsNullOrEmpty(text)) return;
            Match m = _TypeName.Match(text);
            if (m.Success) problems.Add(where + " contains a .NET type name near '" + Excerpt(text, m.Index) + "'");
            Match p = _Placeholder.Match(text);
            if (p.Success) problems.Add(where + " contains the unexpanded placeholder '" + p.Value + "'");
        }

        private static string Excerpt(string text, int index)
        {
            int start = Math.Max(0, index - 20);
            int length = Math.Min(text.Length - start, 60);
            return text.Substring(start, length).Replace('\n', ' ');
        }
    }
}
