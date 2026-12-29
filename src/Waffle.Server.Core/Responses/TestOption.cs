namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// A number, or a list of them, that a generator uses to make its cases, such as the levels of difficulty.
    /// </summary>
    public class TestOption
    {
        private string _Name = "";
        private List<int> _Values = new List<int>();
        private List<int> _Original = new List<int>();

        /// <summary>
        /// Name.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// Whether it takes several numbers. The cases use them in turn.
        /// </summary>
        public bool List { get; set; }

        /// <summary>
        /// Numbers now. One when <c>list</c> is false.
        /// </summary>
        public List<int> Values
        {
            get { return _Values; }
            set { _Values = value ?? new List<int>(); }
        }

        /// <summary>
        /// Numbers as the test shipped or was uploaded.
        /// </summary>
        public List<int> Original
        {
            get { return _Original; }
            set { _Original = value ?? new List<int>(); }
        }
    }
}
