namespace Waffle.Packs
{
    /// <summary>
    /// Whether the tests noticed one mutant.
    /// </summary>
    public class PackMutantOutcome
    {
        private string _Id = "";
        private string _Reason = "";

        /// <summary>
        /// Mutant id. Never null.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// False when the text to change was not in the file.
        /// </summary>
        public bool Applied { get; set; }

        /// <summary>
        /// True when the tests failed with the mutant in place.
        /// </summary>
        public bool Killed { get; set; }

        /// <summary>
        /// Why. Never null.
        /// </summary>
        public string Reason
        {
            get { return _Reason; }
            set { _Reason = value ?? ""; }
        }
    }
}
