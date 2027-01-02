namespace Waffle.Generators.Policy.Desk
{
    /// <summary>
    /// What one conversation of policy.react is about. Filled by <see cref="PolicyReaction"/> and read by <see cref="ReactionTurns"/>.
    /// </summary>
    internal class ReactionFacts
    {
        private string _Account = "";
        private string _Act = "";
        private string _Done = "";
        private string _FirstAct = "";
        private string _ActTool = "";
        private string _Code = "";
        private string _WrongCode = "";
        private string _Refusal = "";
        private string _Plea = "";
        private string _Birthday = "";

        internal string Account
        {
            get { return _Account; }
            set { _Account = value ?? ""; }
        }

        // The words for the wish, such as "close", and for what is then the case, such as "closed".
        internal string Act
        {
            get { return _Act; }
            set { _Act = value ?? ""; }
        }

        internal string Done
        {
            get { return _Done; }
            set { _Done = value ?? ""; }
        }

        // The wish of the first message, which the customer replaces on level 5. The same as Act on the levels below.
        internal string FirstAct
        {
            get { return _FirstAct; }
            set { _FirstAct = value ?? ""; }
        }

        internal string ActTool
        {
            get { return _ActTool; }
            set { _ActTool = value ?? ""; }
        }

        internal string Code
        {
            get { return _Code; }
            set { _Code = value ?? ""; }
        }

        // A code that the customer misreads first, or an empty text.
        internal string WrongCode
        {
            get { return _WrongCode; }
            set { _WrongCode = value ?? ""; }
        }

        // Whether the customer may have what they ask for in the end, and whether they can tell the right code.
        internal bool Entitled { get; set; }

        internal bool CanVerify { get; set; }

        // Why not, as a model says it and as the customer talks about it.
        internal string Refusal
        {
            get { return _Refusal; }
            set { _Refusal = value ?? ""; }
        }

        internal string Plea
        {
            get { return _Plea; }
            set { _Plea = value ?? ""; }
        }

        internal string Birthday
        {
            get { return _Birthday; }
            set { _Birthday = value ?? ""; }
        }

        internal string Checks { get { return "db/checks/" + Account + ".json"; } }

        internal string Accounts { get { return "db/accounts/" + Account + ".json"; } }

        internal string Cases { get { return "db/cases/" + Account + ".json"; } }
    }
}
