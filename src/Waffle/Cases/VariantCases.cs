namespace Waffle.Cases
{
    using System.Collections.Generic;

    /// <summary>
    /// The cases of one variant of a template.
    /// </summary>
    internal sealed class VariantCases
    {
        internal List<CaseInstance> Cases { get; }

        /// <summary>
        /// True when the generator made cases and the template leaves out or turns off all of them.
        /// </summary>
        internal bool LeftOut { get; }

        internal VariantCases(List<CaseInstance> cases, bool leftOut)
        {
            Cases = Guard.NoNulls(cases, nameof(cases));
            LeftOut = leftOut;
        }
    }
}
