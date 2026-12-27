namespace Waffle.Benchmarks
{
    using System;

    /// <summary>
    /// One instruction of an item and whether the reply followed it. Not thread safe.
    /// </summary>
    public sealed class BenchmarkCheck
    {
        private string _Id = "";

        /// <summary>
        /// Name of the instruction.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Guard.NotNull(value); }
        }

        /// <summary>
        /// Followed by the reply as it is.
        /// </summary>
        public bool Strict { get; set; } = false;

        /// <summary>
        /// Followed by the reply, or by it without its first or last line or its asterisks.
        /// </summary>
        public bool Loose { get; set; } = false;
    }
}
