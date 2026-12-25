namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Commands that must succeed on the untouched fixture. Validation runs them, so a broken fixture is not mistaken for a hard task.
    /// </summary>
    public class PackChecks
    {
        private List<PackCommand> _Build = new List<PackCommand>();
        private List<PackCommand> _Test = new List<PackCommand>();

        /// <summary>
        /// Commands that build the fixture. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackCommand> Build
        {
            get { return _Build; }
            set { _Build = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Commands that run its tests. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackCommand> Test
        {
            get { return _Test; }
            set { _Test = Guard.NoNulls(value); }
        }
    }
}
