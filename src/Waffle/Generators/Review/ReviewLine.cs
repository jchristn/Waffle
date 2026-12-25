namespace Waffle.Generators.Review
{
    /// <summary>
    /// One line of a changed file.
    /// </summary>
    public class ReviewLine
    {
        private ReviewLineEnum _Kind = ReviewLineEnum.Context;
        private string _Text = "";
        private string _Region = "";

        /// <summary>
        /// What the change does with the line. Default Context.
        /// </summary>
        public ReviewLineEnum Kind
        {
            get { return _Kind; }
            set { _Kind = Guard.Known(value); }
        }

        /// <summary>
        /// The line without its line break. Never null.
        /// </summary>
        public string Text
        {
            get { return _Text; }
            set { _Text = value ?? ""; }
        }

        /// <summary>
        /// Name of the part of the change the line belongs to, or empty. Defects replace whole parts.
        /// </summary>
        public string Region
        {
            get { return _Region; }
            set { _Region = value ?? ""; }
        }
    }
}
