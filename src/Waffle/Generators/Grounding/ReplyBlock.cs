namespace Waffle.Generators.Grounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using Waffle.Graders;

    /// <summary>
    /// A stretch of a reply that is either prose or the inside of one code fence.
    /// </summary>
    public class ReplyBlock
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(1);
        private static readonly Regex _Comment = new Regex(@"(?:^\s*|\s)#\s?(?<c>.*)$", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Message = new Regex(@"\b(?:raise|print|Error|Exception)\b.*?[""'](?<c>[^""']{12,})", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Quoted = new Regex(@"^\s*(?:f?[""'])(?<c>.*?)[""']?[,)]*\s*$", RegexOptions.CultureInvariant, _Timeout);
        private List<string> _Lines = new List<string>();

        /// <summary>
        /// True for the inside of a code fence.
        /// </summary>
        public bool Code { get; set; } = false;

        /// <summary>
        /// Lines without the fence. Null counts as empty.
        /// </summary>
        public List<string> Lines
        {
            get { return _Lines; }
            set { _Lines = value ?? new List<string>(); }
        }

        /// <summary>
        /// Split a reply into its blocks, in order. Empty prose blocks are left out.
        /// </summary>
        /// <param name="text">Reply.</param>
        /// <returns>Blocks.</returns>
        public static List<ReplyBlock> Read(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            List<ReplyBlock> ret = new List<ReplyBlock>();
            ReplyBlock current = new ReplyBlock();
            foreach (string line in ResponseText.Lines(text))
            {
                if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
                {
                    if (current.Code || current.Lines.Any(l => l.Trim().Length > 0)) ret.Add(current);
                    current = new ReplyBlock { Code = !current.Code };
                    continue;
                }
                current.Lines.Add(line);
            }
            if (current.Lines.Any(l => l.Trim().Length > 0)) ret.Add(current);
            return ret;
        }

        /// <summary>
        /// The text of a comment on a line of Python code, or an empty string.
        /// </summary>
        /// <param name="line">Line.</param>
        /// <returns>Comment without its mark.</returns>
        public static string Comment(string line)
        {
            ArgumentNullException.ThrowIfNull(line);
            Match m = _Comment.Match(line);
            return m.Success ? PhraseBook.Normalize(m.Groups["c"].Value).Trim() : "";
        }

        /// <summary>
        /// Sentences, normalized and without backticks: of prose, or of the comments, docstrings and messages of code.
        /// </summary>
        /// <returns>Sentences.</returns>
        public List<string> Sentences()
        {
            StringBuilder sb = new StringBuilder();
            bool docstring = false;
            foreach (string line in Lines)
            {
                if (!Code)
                {
                    // A list item, heading or blank line ends a sentence; another line break does not.
                    bool starts = Regex.IsMatch(line, @"^\s*(?:$|[-*+#>|]|\d+[.)]\s)", RegexOptions.CultureInvariant, _Timeout);
                    sb.Append(starts ? '\n' : ' ').Append(line);
                    if (line.TrimStart().StartsWith('#')) sb.Append('\n');
                    continue;
                }
                bool quotes = line.Contains("\"\"\"", StringComparison.Ordinal);
                string comment = Comment(line);
                Match message = _Message.Match(line);
                Match quoted = _Quoted.Match(line);
                if (docstring || quotes) sb.Append(' ').Append(line.Replace("\"\"\"", " ", StringComparison.Ordinal));
                else if (comment.Length > 0) sb.Append(' ').Append(comment);
                else if (message.Success) sb.Append('\n').Append(message.Groups["c"].Value);
                else if (quoted.Success) sb.Append(' ').Append(quoted.Groups["c"].Value);
                else sb.Append('\n');
                if (quotes && line.IndexOf("\"\"\"", StringComparison.Ordinal) == line.LastIndexOf("\"\"\"", StringComparison.Ordinal)) docstring = !docstring;
            }
            List<string> ret = new List<string>();
            foreach (string part in sb.ToString().Split('\n'))
                foreach (string sentence in ResponseText.Sentences(PhraseBook.Normalize(Regex.Replace(part, @"`|,?\s*(?:\.{3}|\u2026)", "", RegexOptions.CultureInvariant, _Timeout))))
                    ret.Add(sentence);
            return ret;
        }
    }
}
