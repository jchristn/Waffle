namespace Waffle.Cli.Tui.Editor
{
    using System;

    /// <summary>
    /// Where one template object sits in a suite file's text.
    /// </summary>
    public class TemplateSpan
    {
        private int _Index = 0;
        private string _Id = "";
        private int _Start = 0;
        private int _End = 0;
        private int _IdStart = -1;
        private int _IdEnd = -1;
        private string _Indent = "";

        /// <summary>
        /// Index of the template in the file's templates array.
        /// Values below 0 count as 0.
        /// </summary>
        public int Index
        {
            get { return _Index; }
            set { _Index = CliGuard.AtLeast(value, 0); }
        }

        /// <summary>
        /// Template id, or an empty string when the object has no string id.
        /// Not null.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Character offset of the opening brace.
        /// Values below 0 count as 0.
        /// </summary>
        public int Start
        {
            get { return _Start; }
            set { _Start = CliGuard.AtLeast(value, 0); }
        }

        /// <summary>
        /// Character offset just after the closing brace.
        /// Values below 0 count as 0.
        /// </summary>
        public int End
        {
            get { return _End; }
            set { _End = CliGuard.AtLeast(value, 0); }
        }

        /// <summary>
        /// Character offset of the id string's opening quote, or -1.
        /// Values below -1 count as -1.
        /// </summary>
        public int IdStart
        {
            get { return _IdStart; }
            set { _IdStart = CliGuard.AtLeast(value, -1); }
        }

        /// <summary>
        /// Character offset just after the id string's closing quote, or -1.
        /// Values below -1 count as -1.
        /// </summary>
        public int IdEnd
        {
            get { return _IdEnd; }
            set { _IdEnd = CliGuard.AtLeast(value, -1); }
        }

        /// <summary>
        /// The whitespace before the opening brace on its line (the template's indentation).
        /// Not null.
        /// </summary>
        public string Indent
        {
            get { return _Indent; }
            set { _Indent = CliGuard.NotNull(value); }
        }
    }
}
