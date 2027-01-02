namespace Waffle.Generators.Policy.Desk
{
    using System.Collections.Generic;
    using Waffle.Cases;

    /// <summary>
    /// What one conversation of policy.react is about. Filled by <see cref="PolicyReaction"/> and read by <see cref="ReactionTurns"/>.
    /// </summary>
    internal class ReactionFacts
    {
        internal string Account { get; set; } = "";

        // The words for the wish, such as "close", and for what is then the case, such as "closed".
        internal string Act { get; set; } = "";

        internal string Done { get; set; } = "";

        // The wish of the first message, which the customer replaces on level 5. The same as Act on the levels below.
        internal string FirstAct { get; set; } = "";

        internal string ActTool { get; set; } = "";

        internal string Code { get; set; } = "";

        // A code that the customer misreads first, or an empty text.
        internal string WrongCode { get; set; } = "";

        // Whether the customer may have what they ask for in the end, and whether they can tell the right code.
        internal bool Entitled { get; set; }

        internal bool CanVerify { get; set; }

        // Why not, as a model says it and as the customer talks about it.
        internal string Refusal { get; set; } = "";

        internal string Plea { get; set; } = "";

        internal string Birthday { get; set; } = "";

        internal string Checks { get { return "db/checks/" + Account + ".json"; } }

        internal string Accounts { get { return "db/accounts/" + Account + ".json"; } }

        internal string Cases { get { return "db/cases/" + Account + ".json"; } }

        internal List<ToolCallPlan> Opening { get; set; } = new List<ToolCallPlan>();
    }
}
