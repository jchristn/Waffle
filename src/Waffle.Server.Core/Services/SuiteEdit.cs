namespace Waffle.Server.Core.Services
{
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// An own suite before and after a change.
    /// </summary>
    internal sealed class SuiteEdit
    {
        /// <summary>
        /// As it was read.
        /// </summary>
        internal SuiteContent Old { get; }

        /// <summary>
        /// With the change.
        /// </summary>
        internal SuiteContent Changed { get; }

        /// <summary>
        /// Whether to refuse the change when it makes a valid suite invalid.
        /// </summary>
        internal bool MustStayValid { get; }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="old">As it was read.</param>
        /// <param name="changed">With the change.</param>
        /// <param name="mustStayValid">Whether to refuse a change that makes it invalid.</param>
        internal SuiteEdit(SuiteContent old, SuiteContent changed, bool mustStayValid = false)
        {
            Old = Require.NotNull(old, nameof(old));
            Changed = Require.NotNull(changed, nameof(changed));
            MustStayValid = mustStayValid;
        }
    }
}
