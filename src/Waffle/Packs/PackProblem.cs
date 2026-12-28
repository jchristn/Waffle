namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One thing wrong with a pack.
    /// </summary>
    public class PackProblem
    {
        private string _Path = "";
        private string _Message = "";
        private string _Code = "";
        private Dictionary<string, string> _Parameters = new Dictionary<string, string>();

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
        /// What is wrong, as one of <see cref="PackProblemCodes"/>. Empty when nothing gave one. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public string Code
        {
            get { return _Code; }
            set { _Code = Guard.NotNull(value); }
        }

        /// <summary>
        /// Values that belong to the code, by name. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public Dictionary<string, string> Parameters
        {
            get { return _Parameters; }
            set { _Parameters = Guard.NotNull(value); }
        }

        internal static PackProblem Of(string path, string code, string message, params string[] parameters)
        {
            ArgumentNullException.ThrowIfNull(parameters);
            PackProblem ret = new PackProblem { Path = path, Code = code, Message = message };
            for (int i = 0; i + 1 < parameters.Length; i += 2) ret.Parameters[parameters[i]] = parameters[i + 1];
            return ret;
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
