namespace Waffle.Generators.Instructions
{
    using Waffle.Cases;

    /// <summary>
    /// One rule of the instruction-capacity bank: how it is stated, how it is checked, and the text that satisfies or
    /// breaks it.
    /// </summary>
    public class CapacityRule
    {
        private string _Text = "";
        private CheckSpec _Check = new CheckSpec();
        private string _Slot = "body";
        private string _Satisfy = "";
        private string _Violate = "";

        /// <summary>
        /// The rule as stated in the prompt.
        /// </summary>
        public string Text
        {
            get { return _Text; }
            set { _Text = value ?? ""; }
        }

        /// <summary>
        /// The constraints check (Id is set when the case is built).
        /// </summary>
        public CheckSpec Check
        {
            get { return _Check; }
            set { _Check = value ?? new CheckSpec(); }
        }

        /// <summary>
        /// Where the rule acts: body (a sentence), start (first line), end (last line) or heading.
        /// </summary>
        public string Slot
        {
            get { return _Slot; }
            set { _Slot = value ?? "body"; }
        }

        /// <summary>
        /// Text that satisfies the rule, or empty when satisfying means leaving something out.
        /// </summary>
        public string Satisfy
        {
            get { return _Satisfy; }
            set { _Satisfy = value ?? ""; }
        }

        /// <summary>
        /// Text that breaks the rule, or empty when breaking means leaving something out.
        /// </summary>
        public string Violate
        {
            get { return _Violate; }
            set { _Violate = value ?? ""; }
        }
    }
}
