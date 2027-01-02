namespace Waffle.Generators.Grounding.Sources
{
    /// <summary>
    /// A change of one section of a policy.
    /// </summary>
    internal sealed class PolicyChange
    {
        internal int Section { get; }

        /// <summary>
        /// 0 for adults, 1 for students, 2 for both.
        /// </summary>
        internal int Who { get; }

        /// <summary>
        /// The new value, or the difference of a relative change. 0 brings the original section back.
        /// </summary>
        internal int Amount { get; }

        internal bool Relative { get; }

        internal PolicyChange(int section, int who, int amount, bool relative)
        {
            Section = section;
            Who = who;
            Amount = amount;
            Relative = relative;
        }
    }
}
