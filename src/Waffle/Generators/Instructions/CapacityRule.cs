namespace Waffle.Generators.Instructions
{
    using Waffle.Cases;

    /// <summary>
    /// One rule of the instruction-capacity bank: how it is stated, how it is checked, and the text that satisfies or
    /// breaks it.
    /// </summary>
    public class CapacityRule
    {
        /// <summary>
        /// The rule as stated in the prompt.
        /// </summary>
        public string Text { get; set; } = "";

        /// <summary>
        /// The constraints check (Id is set when the case is built).
        /// </summary>
        public CheckSpec Check { get; set; } = new CheckSpec();

        /// <summary>
        /// Where the rule acts: body (a sentence), start (first line), end (last line) or heading.
        /// </summary>
        public string Slot { get; set; } = "body";

        /// <summary>
        /// Text that satisfies the rule, or empty when satisfying means leaving something out.
        /// </summary>
        public string Satisfy { get; set; } = "";

        /// <summary>
        /// Text that breaks the rule, or empty when breaking means leaving something out.
        /// </summary>
        public string Violate { get; set; } = "";
    }
}
