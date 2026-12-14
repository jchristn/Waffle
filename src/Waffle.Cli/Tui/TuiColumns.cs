namespace Waffle.Cli.Tui
{
    using System;
    using TUIKit.Widgets;

    /// <summary>
    /// Builds DataTable columns with a width share, so ids and evidence get room and short numbers stay narrow.
    /// </summary>
    public static class TuiColumns
    {
        /// <summary>
        /// A weighted column.
        /// </summary>
        /// <typeparam name="T">Row type.</typeparam>
        /// <param name="header">Header text.</param>
        /// <param name="value">Cell text.</param>
        /// <param name="sortable">True when the column sorts.</param>
        /// <param name="weight">Share of the remaining width, at least 1.</param>
        /// <param name="minWidth">Minimum width, at least 1.</param>
        /// <returns>Column.</returns>
        /// <exception cref="ArgumentNullException">Header or value is null.</exception>
        public static DataColumn<T> Of<T>(string header, Func<T, string> value, bool sortable, int weight, int minWidth)
        {
            ArgumentNullException.ThrowIfNull(header);
            ArgumentNullException.ThrowIfNull(value);
            DataColumn<T> column = new DataColumn<T>(header, value, sortable);
            column.Weight = Math.Max(1, weight);
            column.MinWidth = Math.Max(1, minWidth);
            return column;
        }

        /// <summary>
        /// A fixed-width column.
        /// </summary>
        /// <typeparam name="T">Row type.</typeparam>
        /// <param name="header">Header text.</param>
        /// <param name="value">Cell text.</param>
        /// <param name="sortable">True when the column sorts.</param>
        /// <param name="width">Width in columns, at least 1.</param>
        /// <returns>Column.</returns>
        /// <exception cref="ArgumentNullException">Header or value is null.</exception>
        public static DataColumn<T> Fixed<T>(string header, Func<T, string> value, bool sortable, int width)
        {
            ArgumentNullException.ThrowIfNull(header);
            ArgumentNullException.ThrowIfNull(value);
            DataColumn<T> column = new DataColumn<T>(header, value, sortable);
            column.Width = Math.Max(1, width);
            return column;
        }
    }
}
