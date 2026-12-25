namespace Waffle.Generators.Review
{
    using Waffle.Cases;

    /// <summary>
    /// A defect in a change: how to recognize it, where it is and how a good finding describes it.
    /// </summary>
    public class ReviewSeed
    {
        private SeededItem _Item = new SeededItem();
        private string _Description = "";

        /// <summary>
        /// Id, keywords and locations, as the grader reads them. Never null.
        /// </summary>
        public SeededItem Item
        {
            get { return _Item; }
            set { _Item = value ?? new SeededItem(); }
        }

        /// <summary>
        /// What is wrong and what it causes. Never null.
        /// </summary>
        public string Description
        {
            get { return _Description; }
            set { _Description = value ?? ""; }
        }
    }
}
