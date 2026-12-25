namespace Waffle.Packs
{
    using System;

    /// <summary>
    /// A program the pack needs on the computer that runs it.
    /// </summary>
    public class PackTool
    {
        private string _Name = "";
        private PackCommand _Probe = new PackCommand();

        /// <summary>
        /// Name that tasks refer to, unique in the pack. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public string Name
        {
            get { return _Name; }
            set { _Name = Guard.NotNull(value); }
        }

        /// <summary>
        /// Command that exits with 0 when the program is installed. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public PackCommand Probe
        {
            get { return _Probe; }
            set { _Probe = Guard.NotNull(value); }
        }

        /// <summary>
        /// What to install when it is missing, or null.
        /// </summary>
        public string? Hint { get; set; }
    }
}
