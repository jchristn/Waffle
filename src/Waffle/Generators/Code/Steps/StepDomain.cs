namespace Waffle.Generators.Code.Steps
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The names of the tables and columns of a code.program case. Thread safe (immutable).
    /// </summary>
    public class StepDomain
    {
        /// <summary>
        /// Name of the main table, also the plural of its rows.
        /// </summary>
        public string Main { get; }

        /// <summary>
        /// Column that numbers the rows, also the name of one row.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// Text column that both tables have.
        /// </summary>
        public string Key { get; }

        /// <summary>
        /// Name of the second table, also the plural of the text column.
        /// </summary>
        public string Side { get; }

        /// <summary>
        /// First number column.
        /// </summary>
        public string First { get; }

        /// <summary>
        /// Second number column.
        /// </summary>
        public string Second { get; }

        /// <summary>
        /// Name of the product of both number columns.
        /// </summary>
        public string Product { get; }

        /// <summary>
        /// Values of the text column.
        /// </summary>
        public IReadOnlyList<string> Keys { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="main">Main table. Not null.</param>
        /// <param name="id">Number of a row. Not null.</param>
        /// <param name="key">Text column. Not null.</param>
        /// <param name="side">Second table. Not null.</param>
        /// <param name="first">First number. Not null.</param>
        /// <param name="second">Second number. Not null.</param>
        /// <param name="product">Product. Not null.</param>
        /// <param name="keys">Values of the text column. Not null.</param>
        public StepDomain(string main, string id, string key, string side, string first, string second, string product, params string[] keys)
        {
            ArgumentNullException.ThrowIfNull(main);
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(key);
            ArgumentNullException.ThrowIfNull(side);
            ArgumentNullException.ThrowIfNull(first);
            ArgumentNullException.ThrowIfNull(second);
            ArgumentNullException.ThrowIfNull(product);
            Main = main;
            Id = id;
            Key = key;
            Side = side;
            First = first;
            Second = second;
            Product = product;
            Keys = new List<string>(Guard.NoNulls(keys, nameof(keys)));
        }
    }
}
