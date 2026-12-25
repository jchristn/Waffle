namespace Waffle.Packs
{
    using System;

    /// <summary>
    /// A deliberate mistake that good tests must notice.
    /// </summary>
    public class PackMutant
    {
        private string _Id = "";
        private string _File = "";
        private string _Find = "";
        private string _Replace = "";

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
        /// File in the workspace to change. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public string File
        {
            get { return _File; }
            set { _File = Guard.NotNull(value); }
        }

        /// <summary>
        /// Text to replace. The first occurrence counts. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public string Find
        {
            get { return _Find; }
            set { _Find = Guard.NotNull(value); }
        }

        /// <summary>
        /// Text to put there. May be empty. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public string Replace
        {
            get { return _Replace; }
            set { _Replace = Guard.NotNull(value); }
        }
    }
}
