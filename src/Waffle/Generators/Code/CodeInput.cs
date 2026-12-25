namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// The arguments of a call to a generated function: a list of integers and, for most functions, one integer.
    /// </summary>
    public class CodeInput
    {
        private List<long> _Values = new List<long>();

        /// <summary>
        /// The list argument.
        /// </summary>
        public List<long> Values
        {
            get { return _Values; }
            set { _Values = value ?? new List<long>(); }
        }

        /// <summary>
        /// The integer argument, or null when the function takes only the list.
        /// Any value is valid.
        /// </summary>
        public long? Argument { get; set; } = null;

        /// <summary>
        /// The call expression, the same in Python and JavaScript: name([1, 2, 3], 4).
        /// </summary>
        /// <param name="name">Function name.</param>
        /// <returns>Call text.</returns>
        public string Call(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            string list = "[" + String.Join(", ", Values.Select(v => v.ToString(CultureInfo.InvariantCulture))) + "]";
            return name + "(" + list + (Argument == null ? "" : ", " + Argument.Value.ToString(CultureInfo.InvariantCulture)) + ")";
        }
    }
}
