namespace Waffle.Packs
{
    /// <summary>
    /// An item and the text that mentions it.
    /// </summary>
    public class PackSeededMatch
    {
        private string _Id = "";
        private string _Text = "";

        /// <summary>
        /// Item id. Never null.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// The matching text, shortened. Never null.
        /// </summary>
        public string Text
        {
            get { return _Text; }
            set { _Text = value ?? ""; }
        }
    }
}
