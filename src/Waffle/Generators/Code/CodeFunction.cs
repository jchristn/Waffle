namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;

    /// <summary>
    /// The source lines of a generated function and the line number of every mutation site.
    /// </summary>
    public class CodeFunction
    {
        private string _Name = "";
        private List<string> _Lines = new List<string>();
        private Dictionary<string, int> _Sites = new Dictionary<string, int>(StringComparer.Ordinal);
        private CodeLanguageEnum _Language = CodeLanguageEnum.Python;

        /// <summary>
        /// Function name as written in the code.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// Language.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public CodeLanguageEnum Language
        {
            get { return _Language; }
            set { _Language = Guard.Defined(value); }
        }

        /// <summary>
        /// Source lines.
        /// </summary>
        public List<string> Lines
        {
            get { return _Lines; }
            set { _Lines = value ?? new List<string>(); }
        }

        /// <summary>
        /// One-based line number of each mutation site, by mutation key.
        /// </summary>
        public Dictionary<string, int> Sites
        {
            get { return _Sites; }
            set { _Sites = value ?? new Dictionary<string, int>(StringComparer.Ordinal); }
        }

        /// <summary>
        /// Append a line.
        /// </summary>
        /// <param name="line">Line.</param>
        public void Add(string line)
        {
            ArgumentNullException.ThrowIfNull(line);
            Lines.Add(line);
        }

        /// <summary>
        /// Append a line that is the site of one or more mutations.
        /// </summary>
        /// <param name="line">Line.</param>
        /// <param name="keys">Mutation keys sited on this line.</param>
        public void Site(string line, params string[] keys)
        {
            ArgumentNullException.ThrowIfNull(line);
            Guard.NoNulls(keys, nameof(keys));
            Lines.Add(line);
            foreach (string k in keys) Sites[k] = Lines.Count;
        }

        /// <summary>
        /// The source lines numbered for display: right-aligned numbers, a bar, then the line.
        /// </summary>
        /// <returns>Text.</returns>
        public string Numbered()
        {
            StringBuilder sb = new StringBuilder();
            int width = Lines.Count.ToString(CultureInfo.InvariantCulture).Length;
            for (int i = 0; i < Lines.Count; i++)
                sb.Append((i + 1).ToString(CultureInfo.InvariantCulture).PadLeft(width)).Append(" | ").Append(Lines[i]).Append('\n');
            return sb.ToString();
        }

        /// <summary>
        /// The source as plain text.
        /// </summary>
        /// <returns>Text.</returns>
        public string Text()
        {
            return String.Join("\n", Lines) + "\n";
        }
    }
}
