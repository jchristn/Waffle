namespace Waffle.Packs
{
    /// <summary>
    /// A field that conversion could not carry over.
    /// </summary>
    public class PackUnmappedField
    {
        private string _Path = "";
        private string _Value = "";
        private string _Note = "";

        /// <summary>
        /// JSON path in the original manifest. Never null.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = value ?? ""; }
        }

        /// <summary>
        /// Its value, shortened. Never null.
        /// </summary>
        public string Value
        {
            get { return _Value; }
            set { _Value = value ?? ""; }
        }

        /// <summary>
        /// True when the field was left out on purpose, because a pack has no use for it. Nothing needs to be done then.
        /// Default false.
        /// </summary>
        public bool Ignored { get; set; } = false;

        /// <summary>
        /// What to do about it. Never null.
        /// </summary>
        public string Note
        {
            get { return _Note; }
            set { _Note = value ?? ""; }
        }
    }
}
