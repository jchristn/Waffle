namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// New value of an option of a generator.
    /// </summary>
    public class TestOptionValue
    {
        private string _Name = "";
        private List<int> _Values = new List<int>();

        /// <summary>
        /// Name from <c>TestDetail.options</c>. At most 256 characters.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = TestLimits.Name(value) ?? ""; }
        }

        /// <summary>
        /// The numbers, 0 to 1,000,000 each. One when <c>list</c> of the option is false. At most 100 entries.
        /// </summary>
        public List<int> Values
        {
            get { return _Values; }
            set { _Values = TestLimits.Numbers(value); }
        }
    }
}
