namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// How a value that changes from case to case is drawn: one of <c>pick</c>, or a whole number from <c>min</c> to <c>max</c>.
    /// </summary>
    public class TestParameter
    {
        private List<string>? _Pick = null;

        /// <summary>
        /// Texts to choose from. Counts before <c>min</c> and <c>max</c>. At most 1,000 entries.
        /// </summary>
        public List<string>? Pick
        {
            get { return _Pick; }
            set { _Pick = TestLimits.Texts(value, TestLimits.MaxText); }
        }

        /// <summary>
        /// Smallest number. Any value is valid.
        /// </summary>
        public int? Min { get; set; }

        /// <summary>
        /// Largest number. Not below <c>min</c>. Any value is valid.
        /// </summary>
        public int? Max { get; set; }
    }
}
