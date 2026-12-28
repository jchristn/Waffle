namespace Waffle.Cases
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// An item seeded into a case that the model should find or name.
    /// </summary>
    public class SeededItem
    {
        private string _Id = "";
        private List<string> _Keywords = new List<string>();
        private List<SeededLocation>? _Locations = null;
        private List<string>? _PlaceKeywords = null;
        private string? _Description = null;

        /// <summary>
        /// Item identifier, used in the check id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// The item counts as found when any keyword appears (case-insensitive). A keyword starting with "re:" is a regular expression.
        /// </summary>
        public List<string> Keywords
        {
            get { return _Keywords; }
            set { _Keywords = value ?? new List<string>(); }
        }

        /// <summary>
        /// Where the item sits, for checks with a review: a finding at any of these places is at the right one. Null
        /// (default) when the place is not graded.
        /// </summary>
        /// <exception cref="ArgumentException">The list holds null.</exception>
        public List<SeededLocation>? Locations
        {
            get { return _Locations; }
            set { _Locations = value == null ? null : Guard.NoNulls(value); }
        }

        /// <summary>
        /// Looser keywords, for checks with a review: they count only in a finding at one of the item's locations, where
        /// a word about the topic is enough to tell what the finding means. Null (default) for none.
        /// </summary>
        /// <exception cref="ArgumentException">The list holds null.</exception>
        public List<string>? PlaceKeywords
        {
            get { return _PlaceKeywords; }
            set { _PlaceKeywords = value == null ? null : Guard.NoNulls(value); }
        }

        /// <summary>
        /// What the item is, in words for people. Nothing is graded with it. Null (default) for none.
        /// </summary>
        public string? Description
        {
            get { return _Description; }
            set { _Description = value; }
        }
    }
}
