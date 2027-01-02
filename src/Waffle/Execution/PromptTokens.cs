namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// Estimates how many tokens a text has, from its words, digits and signs. Four characters per token is right for prose only:
    /// in 1,187 requests of three models a token had 2.1 characters in lists of numbers and 5.9 in long prose. The real count was
    /// 0.76 to 1.39 times this estimate for every prompt of 1,000 tokens or more. Thread safe (stateless).
    /// </summary>
    internal static class PromptTokens
    {
        /// <summary>
        /// Estimate a text: one token for a word and one more for every eight letters after the first, one for two digits, one for
        /// a sign, a character outside ASCII, or a run of line breaks or blanks.
        /// </summary>
        /// <param name="text">Text, or null.</param>
        /// <returns>Tokens.</returns>
        internal static long Estimate(string? text)
        {
            if (String.IsNullOrEmpty(text)) return 0;
            long ret = 0;
            int i = 0;
            while (i < text.Length)
            {
                int start = i;
                char c = text[i];
                if (Char.IsAsciiLetter(c))
                {
                    while (i < text.Length && Char.IsAsciiLetter(text[i])) i++;
                    ret += 1 + (i - start - 1) / 8;
                }
                else if (Char.IsAsciiDigit(c))
                {
                    while (i < text.Length && Char.IsAsciiDigit(text[i])) i++;
                    ret += (i - start + 1) / 2;
                }
                else if (c == '\n' || c == '\r')
                {
                    while (i < text.Length && (text[i] == '\n' || text[i] == '\r')) i++;
                    ret++;
                }
                else if (c == ' ' || c == '\t')
                {
                    while (i < text.Length && (text[i] == ' ' || text[i] == '\t')) i++;
                    // A single blank belongs to the word after it.
                    if (i - start > 1) ret++;
                }
                else
                {
                    i++;
                    ret++;
                }
            }
            return ret;
        }

        /// <summary>
        /// Estimate what Waffle itself put into a conversation: the system prompt, the user's turns, tool results, and the arguments
        /// that the tools were called with. Texts of the model are left out, because servers may drop its reasoning, and so are
        /// tool definitions, whose form is up to the server. The result is therefore on the low side.
        /// </summary>
        /// <param name="messages">Messages. Not null.</param>
        /// <returns>Tokens.</returns>
        internal static long Given(IEnumerable<ChatMessage> messages)
        {
            ArgumentNullException.ThrowIfNull(messages);
            return messages.Sum(m => (m.Role == MessageRoleEnum.Assistant ? 0 : Estimate(m.Content)) + (m.ToolCalls ?? new List<ToolCall>()).Sum(c => Estimate(c.Name) + Estimate(c.ArgumentsJson)));
        }

        /// <summary>
        /// Estimate the largest prompt of a case: everything in its largest session, as if the model read every file and answered
        /// like the reference.
        /// </summary>
        /// <param name="testCase">Case. Not null.</param>
        /// <param name="tools">Whether the model gets the tools of the case.</param>
        /// <returns>Tokens.</returns>
        internal static long Largest(CaseInstance testCase, bool tools)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            long ret = 0;
            foreach (SessionScript s in testCase.Sessions)
            {
                long tokens = Estimate(s.System);
                for (int i = 0; i < s.Turns.Count; i++)
                {
                    // The last reply is written, not read. The room for a reply is counted apart.
                    bool last = i + 1 == s.Turns.Count;
                    tokens += TurnPicker.Forms(s.Turns[i]).Max(t => Estimate(t.User) + (last ? 0 : Estimate(t.Reference.Text)) + (tools && s.Tools != null ? t.Reference.ToolCalls.Sum(c => Estimate(c.Name) + Estimate(c.ArgumentsJson)) : 0));
                }
                if (tools && s.Tools != null)
                {
                    tokens += s.Tools.Files.Values.Sum(Estimate) + s.Tools.Scripted.Sum(x => Estimate(x.Result));
                    tokens += new SimulatedToolHost(s.Tools).Definitions.Sum(d => Estimate(d.Name) + Estimate(d.Description) + Estimate(d.ParametersSchemaJson));
                }
                ret = Math.Max(ret, tokens);
            }
            return ret;
        }
    }
}
