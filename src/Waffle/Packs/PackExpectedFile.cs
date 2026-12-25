namespace Waffle.Packs
{
    using System;

    /// <summary>
    /// A workspace file whose bytes must match a file in the pack.
    /// </summary>
    public class PackExpectedFile
    {
        private string _Path = "";
        private string _Expected = "";

        /// <summary>
        /// File in the workspace. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public string Path
        {
            get { return _Path; }
            set { _Path = Guard.NotNull(value); }
        }

        /// <summary>
        /// File in the pack with the expected bytes. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public string Expected
        {
            get { return _Expected; }
            set { _Expected = Guard.NotNull(value); }
        }
    }
}
