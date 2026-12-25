namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One command of a pack. It is an executable and its arguments, never a shell line.
    /// </summary>
    public class PackCommand
    {
        private string _Executable = "";
        private List<string> _Arguments = new List<string>();
        private int _TimeoutSeconds = 600;

        /// <summary>
        /// Program name found on the path, or a path inside the workspace. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public string Executable
        {
            get { return _Executable; }
            set { _Executable = Guard.NotNull(value); }
        }

        /// <summary>
        /// Arguments. Never null and holds no null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<string> Arguments
        {
            get { return _Arguments; }
            set { _Arguments = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Exit code that means success. Default 0. Any value is valid.
        /// </summary>
        public int ExpectedExitCode { get; set; }

        /// <summary>
        /// Seconds the command may run. Default 600, minimum 1, maximum 7200.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Out of range.</exception>
        public int TimeoutSeconds
        {
            get { return _TimeoutSeconds; }
            set { _TimeoutSeconds = Guard.Range((int?)value, 1, 7200)!.Value; }
        }

        /// <summary>
        /// The command as text, for messages and consent. Arguments with spaces or quotes are quoted. Never run this text.
        /// </summary>
        /// <returns>Text.</returns>
        public override string ToString()
        {
            List<string> parts = new List<string> { Quote(Executable) };
            foreach (string a in Arguments) parts.Add(Quote(a));
            return String.Join(" ", parts);
        }

        private static string Quote(string text)
        {
            bool plain = text.Length > 0;
            foreach (char c in text) if (Char.IsWhiteSpace(c) || Char.IsControl(c) || c == '"' || c == '\'') plain = false;
            if (plain) return text;
            System.Text.StringBuilder sb = new System.Text.StringBuilder("\"");
            foreach (char c in text)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (Char.IsControl(c)) sb.Append("\\u").Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }
    }
}
