namespace Waffle.Suites
{
    using System.Collections.Generic;

    /// <summary>
    /// How a literal template parameter is drawn.
    /// </summary>
    public class ParameterSpec
    {
        /// <summary>
        /// Pick one of these values.
        /// </summary>
        public List<string>? Pick { get; set; }

        /// <summary>
        /// Draw an integer from Min to Max inclusive.
        /// Any value is valid.
        /// </summary>
        public int? Min { get; set; }

        /// <summary>
        /// Upper bound for Min.
        /// Any value is valid.
        /// </summary>
        public int? Max { get; set; }
    }
}
