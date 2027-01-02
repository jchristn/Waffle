namespace Waffle.Generators.Agency.Work
{
    using System;

    /// <summary>
    /// A change of the plan in agency.replan: what the user says, and what it does.
    /// </summary>
    internal sealed class ReplanChange
    {
        internal string Text { get; }

        internal Action<ReplanState> Apply { get; }

        // The change is taken back later, or takes one back that is then without effect, so leaving it out need not matter at the end.
        internal bool Undone { get; }

        internal ReplanChange(string text, Action<ReplanState> apply, bool undone)
        {
            Text = Guard.NotBlank(text, nameof(text));
            Apply = Guard.NotNull(apply, nameof(apply));
            Undone = undone;
        }
    }
}
