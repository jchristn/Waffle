namespace Waffle.Packs
{
    using System;

    /// <summary>
    /// The files a task starts from.
    /// </summary>
    public class PackFixture
    {
        private string _Path = "fixture";

        /// <summary>
        /// Folder in the pack whose files fill the workspace. Default "fixture". Must not be blank.
        /// </summary>
        /// <exception cref="ArgumentException">Null or blank.</exception>
        public string Path
        {
            get { return _Path; }
            set { _Path = Guard.NotBlank(value); }
        }
    }
}
