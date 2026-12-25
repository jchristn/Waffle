namespace Waffle.Packs
{
    using System;
    using System.IO;
    using System.Text;

    /// <summary>
    /// Builds the prompt of a task with its attachments in fenced blocks. Thread safe (stateless).
    /// </summary>
    internal static class TaskPrompt
    {
        internal static string Build(TaskPack pack, PackTask task)
        {
            ArgumentNullException.ThrowIfNull(pack);
            ArgumentNullException.ThrowIfNull(task);
            StringBuilder sb = new StringBuilder(task.Prompt);
            foreach (string attachment in task.Attachments)
            {
                string text = PackText.Decode(pack.ReadFile(attachment));
                string name = Path.GetFileName(attachment);
                string fence = new string('`', Math.Max(3, LongestRun(text) + 1));
                string language = name.EndsWith(".diff", StringComparison.OrdinalIgnoreCase) ? "diff" : "";
                sb.Append("\n\n").Append(name).Append(":\n\n").Append(fence).Append(language).Append('\n').Append(text);
                if (!text.EndsWith('\n')) sb.Append('\n');
                sb.Append(fence);
            }
            return sb.ToString();
        }

        private static int LongestRun(string text)
        {
            int longest = 0;
            int run = 0;
            foreach (char c in text)
            {
                run = c == '`' ? run + 1 : 0;
                longest = Math.Max(longest, run);
            }
            return longest;
        }
    }
}
