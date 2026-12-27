namespace Waffle.Generators.Code.Edits
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// Find and replace blocks between marker lines whose words are seeded per case: "OPEN path", the lines to find,
    /// "MIDDLE", the new lines, "CLOSE". Thread safe (immutable).
    /// </summary>
    public class EditBlockFormat
    {
        /// <summary>
        /// Most edits read from a reply.
        /// </summary>
        public const int MaxEdits = 100;

        /// <summary>
        /// Marker before the path.
        /// </summary>
        public string Open { get; }

        /// <summary>
        /// Marker between the lines to find and the new lines.
        /// </summary>
        public string Middle { get; }

        /// <summary>
        /// Marker after the new lines.
        /// </summary>
        public string Close { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="open">Marker before the path. Not blank.</param>
        /// <param name="middle">Marker between both parts. Not blank.</param>
        /// <param name="close">Marker at the end. Not blank.</param>
        /// <exception cref="ArgumentException">A marker is blank, or two are the same.</exception>
        public EditBlockFormat(string open, string middle, string close)
        {
            Open = Guard.NotBlank(open, nameof(open)).Trim();
            Middle = Guard.NotBlank(middle, nameof(middle)).Trim();
            Close = Guard.NotBlank(close, nameof(close)).Trim();
            if (Open == Middle || Middle == Close || Open == Close) throw new ArgumentException("The markers must differ.", nameof(open));
        }

        /// <summary>
        /// Read the blocks of a reply. Text and code fences outside the blocks are ignored, and so is white space around
        /// the markers.
        /// </summary>
        /// <param name="lines">Lines of the reply. Not null.</param>
        /// <returns>Edits, or the problem.</returns>
        public FileEditReply Read(IReadOnlyList<string> lines)
        {
            Guard.NoNulls(lines, nameof(lines));
            FileEditReply ret = new FileEditReply();
            FileEdit? edit = null;
            bool replacing = false;
            for (int i = 0; i < lines.Count; i++)
            {
                string t = lines[i].Trim();
                bool open = t == Open || t.StartsWith(Open + " ", StringComparison.Ordinal);
                if (!open && t != Middle && t != Close)
                {
                    if (edit != null) (replacing ? edit.Replace : edit.Find).Add(lines[i]);
                    continue;
                }
                string at = "line " + (i + 1) + ": ";
                if (open)
                {
                    string path = t.Substring(Open.Length).Trim().Trim('`');
                    if (edit != null) return Fail(ret, at + "a block starts before the one above ends");
                    if (path.Length < 1) return Fail(ret, at + "no file path after " + Open);
                    if (ret.Edits.Count >= MaxEdits) return Fail(ret, "more than " + MaxEdits + " blocks");
                    edit = new FileEdit { Path = path };
                    replacing = false;
                }
                else if (t == Middle)
                {
                    if (edit == null || replacing) return Fail(ret, at + Middle + " is out of place");
                    if (edit.Find.Count < 1) return Fail(ret, at + "no lines to find");
                    replacing = true;
                }
                else
                {
                    if (edit == null || !replacing) return Fail(ret, at + Close + " is out of place");
                    ret.Edits.Add(edit);
                    edit = null;
                }
            }
            if (edit != null) return Fail(ret, "the last block does not end with " + Close);
            if (ret.Edits.Count < 1) return Fail(ret, "no block found");
            return ret;
        }

        /// <summary>
        /// Write edits as blocks.
        /// </summary>
        /// <param name="edits">Edits. Not null.</param>
        /// <returns>Text ending with a newline.</returns>
        public string Write(IEnumerable<FileEdit> edits)
        {
            StringBuilder sb = new StringBuilder();
            foreach (FileEdit e in Guard.NoNulls(edits, nameof(edits)))
            {
                sb.Append(Open).Append(' ').Append(e.Path).Append('\n');
                foreach (string l in e.Find) sb.Append(l).Append('\n');
                sb.Append(Middle).Append('\n');
                foreach (string l in e.Replace) sb.Append(l).Append('\n');
                sb.Append(Close).Append('\n');
            }
            return sb.ToString();
        }

        private static FileEditReply Fail(FileEditReply reply, string problem)
        {
            reply.Problem = problem;
            return reply;
        }
    }
}
