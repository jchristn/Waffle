namespace Waffle.Cli.Console
{
    using System;

    /// <summary>
    /// How result tables are drawn for a particular output.
    /// </summary>
    public class TableRenderOptions
    {
        private int _Width = 120;

        /// <summary>
        /// ANSI colors.
        /// </summary>
        public bool Color { get; set; } = false;

        /// <summary>
        /// Box drawing borders and block bars. When false, plain ASCII columns.
        /// </summary>
        public bool Unicode { get; set; } = true;

        /// <summary>
        /// Width available, in cells. Tables are only as wide as their content, up to this width.
        /// Clamped to 1 to 10000. Default 120.
        /// </summary>
        public int Width
        {
            get { return _Width; }
            set { _Width = Math.Clamp(value, 1, 10000); }
        }

        /// <summary>
        /// Options for a writer: Unicode when its encoding is a Unicode encoding, color from the style, width from the
        /// environment.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="writer">The writer the table goes to. Not null.</param>
        /// <param name="style">Color style for that writer. Not null.</param>
        /// <returns>Options.</returns>
        public static TableRenderOptions For(CliEnvironment env, System.IO.TextWriter writer, ConsoleStyle style)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(writer);
            ArgumentNullException.ThrowIfNull(style);
            TableRenderOptions o = new TableRenderOptions();
            o.Color = style.Enabled;
            string name = writer.Encoding.WebName;
            o.Unicode = name.StartsWith("utf-", StringComparison.OrdinalIgnoreCase);
            if (env.TerminalWidth != null && env.TerminalWidth.Value > 0) o.Width = env.TerminalWidth.Value;
            return o;
        }
    }
}
