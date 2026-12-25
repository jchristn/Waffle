namespace Test.Shared.Docs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>
    /// The parts of a Markdown document that can be compared with the repository.
    /// </summary>
    internal sealed class MarkdownDocument
    {
        private static readonly Regex _Fence = new Regex(@"^\s*(```+|~~~+)\s*(\S*)", RegexOptions.CultureInvariant);
        private static readonly Regex _Heading = new Regex(@"^#{1,6}\s+(.*?)\s*#*\s*$", RegexOptions.CultureInvariant);
        private static readonly Regex _InlineCode = new Regex(@"(`+)(.+?)\1(?!`)", RegexOptions.CultureInvariant);
        private static readonly Regex _Link = new Regex(@"\]\(\s*<?([^)\s>]+)>?(?:\s+""[^""]*"")?\s*\)|^\s*\[[^\]]+\]:\s*(\S+)|(?:src|href)=""([^""]+)""", RegexOptions.CultureInvariant);
        private static readonly string[] _Shells = new string[] { "", "sh", "bash", "shell", "console", "powershell", "text" };

        /// <summary>
        /// Path from the root of the repository, with forward slashes.
        /// </summary>
        internal string Path { get; }

        /// <summary>
        /// Targets of links and images outside code.
        /// </summary>
        internal List<string> Links { get; } = new List<string>();

        /// <summary>
        /// Anchors that headings and named elements give, as GitHub makes them.
        /// </summary>
        internal HashSet<string> Anchors { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Text between backticks.
        /// </summary>
        internal List<string> InlineCode { get; } = new List<string>();

        /// <summary>
        /// Lines of shell examples, without comments and with continued lines joined.
        /// </summary>
        internal List<string> ShellLines { get; } = new List<string>();

        /// <summary>
        /// Whole text.
        /// </summary>
        internal string Text { get; }

        internal MarkdownDocument(string path, string text)
        {
            ArgumentNullException.ThrowIfNull(path);
            ArgumentNullException.ThrowIfNull(text);
            Path = path;
            Text = text.Replace("\r\n", "\n", StringComparison.Ordinal);
            string? fence = null;
            string language = "";
            StringBuilder prose = new StringBuilder();
            string pending = "";
            foreach (string line in Text.Split('\n'))
            {
                Match mark = _Fence.Match(line);
                if (mark.Success && (fence == null || line.Trim().StartsWith(fence, StringComparison.Ordinal)))
                {
                    language = mark.Groups[2].Value;
                    fence = fence == null ? mark.Groups[1].Value : null;
                    pending = "";
                    continue;
                }
                if (fence == null)
                {
                    prose.Append(line).Append('\n');
                    continue;
                }
                if (!_Shells.Contains(language)) continue;
                pending += Regex.Replace(line, @"(^|\s)#.*$", "").TrimEnd();
                if (pending.EndsWith('\\'))
                {
                    pending = pending.Substring(0, pending.Length - 1) + " ";
                    continue;
                }
                if (pending.Trim().Length > 0) ShellLines.Add(pending.Trim());
                pending = "";
            }
            ReadProse(prose.ToString());
        }

        /// <summary>
        /// The anchor of a heading, before a number is added to a repeated one.
        /// </summary>
        /// <param name="heading">Text of the heading.</param>
        /// <returns>Anchor.</returns>
        internal static string AnchorOf(string heading)
        {
            ArgumentNullException.ThrowIfNull(heading);
            string text = Regex.Replace(heading, @"!?\[([^\]]*)\]\([^)]*\)", "$1");
            text = Regex.Replace(text, "<[^>`]+>", "");
            StringBuilder ret = new StringBuilder();
            foreach (char c in text.Trim().ToLowerInvariant())
            {
                if (Char.IsLetterOrDigit(c) || c == '-' || c == '_') ret.Append(c);
                else if (c == ' ') ret.Append('-');
            }
            return ret.ToString();
        }

        private void ReadProse(string prose)
        {
            foreach (string line in prose.Split('\n'))
            {
                Match heading = _Heading.Match(line);
                if (heading.Success)
                {
                    string anchor = AnchorOf(heading.Groups[1].Value);
                    string unique = anchor;
                    for (int n = 1; !Anchors.Add(unique); n++) unique = anchor + "-" + n;
                }
                foreach (Match name in Regex.Matches(line, @"<a\s+(?:id|name)=""([^""]+)""")) Anchors.Add(name.Groups[1].Value);
                string rest = _InlineCode.Replace(line, m =>
                {
                    InlineCode.Add(m.Groups[2].Value.Trim());
                    return "code";
                });
                foreach (Match link in _Link.Matches(rest)) Links.Add(link.Groups.Cast<Group>().Skip(1).First(g => g.Success).Value);
            }
        }
    }
}
