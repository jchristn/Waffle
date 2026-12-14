namespace Waffle.Cli.Tui
{
    using System;
    using System.Collections.Generic;
    using TUIKit.Ascii;
    using TUIKit.Ascii.Fonts;
    using TUIKit.Widgets;

    /// <summary>
    /// The "waffle" wordmark: TUIKit's FIGlet engine with the Small font, as the Armor TUI uses.
    /// </summary>
    public static class WaffleBanner
    {
        /// <summary>
        /// The wordmark text.
        /// </summary>
        public const string Word = "waffle";

        /// <summary>
        /// A widget that draws the wordmark.
        /// </summary>
        /// <returns>Widget.</returns>
        public static AsciiArtText Create()
        {
            return new AsciiArtText(Word, new SmallAsciiFont());
        }

        /// <summary>
        /// Rows the wordmark needs: the font's rows without the blank ones below the glyphs.
        /// </summary>
        /// <returns>Height in rows, at least 1.</returns>
        public static int Height()
        {
            List<string> rows = new List<string>();
            try
            {
                foreach (string row in AsciiArt.Render(Word, new SmallAsciiFont())) rows.Add(row);
            }
            catch (InvalidOperationException)
            {
                return 1;
            }
            while (rows.Count > 0 && rows[rows.Count - 1].Trim().Length == 0) rows.RemoveAt(rows.Count - 1);
            return Math.Max(1, rows.Count);
        }
    }
}
