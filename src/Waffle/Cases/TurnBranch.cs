namespace Waffle.Cases
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Another form of a user turn, for a simulated user who reacts to the model. It is used when every condition that it sets holds after
    /// the turn before. The same behavior always leads to the same words, so a run can be repeated.
    /// <para>Prefer Called and Rules, which read what the model did. Said reads its words, which can be misread.</para>
    /// </summary>
    public class TurnBranch
    {
        /// <summary>
        /// Most branches of a turn.
        /// </summary>
        public const int MaxBranches = 100;

        private string _Id = "";
        private List<string> _Called = new List<string>();
        private List<ToolRule> _Rules = new List<ToolRule>();
        private List<string> _Said = new List<string>();
        private TurnScript _Turn = new TurnScript();

        /// <summary>
        /// Name of the branch, unique in its turn, for example "declined". The transcript records it. Required.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Holds when one of these tools was called without an error since the last message of the user. Empty (default) for no condition.
        /// </summary>
        /// <exception cref="ArgumentException">A name is null.</exception>
        public List<string> Called
        {
            get { return _Called; }
            set { _Called = value == null ? new List<string>() : Guard.NoNulls(value); }
        }

        /// <summary>
        /// Holds when the files of the session meet all of these rules, as they are after the turn before. Paths and messages cannot use
        /// arguments. Empty (default) for no condition.
        /// </summary>
        /// <exception cref="ArgumentException">A rule is null.</exception>
        public List<ToolRule> Rules
        {
            get { return _Rules; }
            set { _Rules = value == null ? new List<ToolRule>() : Guard.NoNulls(value); }
        }

        /// <summary>
        /// Holds when the last reply of the model contains one of these keywords, written as in SeededItem.Keywords. Empty (default) for no
        /// condition.
        /// </summary>
        /// <exception cref="ArgumentException">A keyword is null.</exception>
        public List<string> Said
        {
            get { return _Said; }
            set { _Said = value == null ? new List<string>() : Guard.NoNulls(value); }
        }

        /// <summary>
        /// The turn that is used: words of the user, reference and hints. Its words must differ from those of the other branches. It has no
        /// branches of its own.
        /// </summary>
        public TurnScript Turn
        {
            get { return _Turn; }
            set { _Turn = value ?? new TurnScript(); }
        }
    }
}
