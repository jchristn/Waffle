namespace Waffle.Packs
{
    using System;

    /// <summary>
    /// One thing wrong with a pack.
    /// </summary>
    public class PackProblem
    {
        private string _Path = "";
        private string _Message = "";

        /// <summary>
        /// Where: a JSON path into the manifest such as $.tasks[0].grader.type, or a file path inside the pack. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public string Path
        {
            get { return _Path; }
            set { _Path = Guard.NotNull(value); }
        }

        /// <summary>
        /// What is wrong. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public string Message
        {
            get { return _Message; }
            set { _Message = Guard.NotNull(value); }
        }

        /// <summary>
        /// The path and the message.
        /// </summary>
        /// <returns>Text.</returns>
        public override string ToString()
        {
            return Path + ": " + Message;
        }
    }
}
