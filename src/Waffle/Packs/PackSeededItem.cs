namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Something a good answer must mention.
    /// </summary>
    public class PackSeededItem
    {
        private string _Id = "";
        private List<string> _Keywords = new List<string>();

        /// <summary>
        /// Unique in the task. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public string Id
        {
            get { return _Id; }
            set { _Id = Guard.NotNull(value); }
        }

        /// <summary>
        /// What it is, or null.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Phrases that count as a mention, compared without case. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<string> Keywords
        {
            get { return _Keywords; }
            set { _Keywords = Guard.NoNulls(value); }
        }
    }
}
