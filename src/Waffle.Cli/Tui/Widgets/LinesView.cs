namespace Waffle.Cli.Tui.Widgets
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using TUIKit;
    using TUIKit.Widgets;

    /// <summary>
    /// A fixed block of styled lines, clipped to its region. Not focusable. Not thread safe; use it from the UI loop.
    /// </summary>
    public class LinesView : IWidget
    {
        private List<StyledText> _Lines = new List<StyledText>();

        /// <summary>
        /// The lines shown.
        /// </summary>
        public List<StyledText> Lines
        {
            get { return new List<StyledText>(_Lines); }
            set { _Lines = value != null ? new List<StyledText>(value) : new List<StyledText>(); }
        }

        /// <summary>
        /// Instantiate an empty view.
        /// </summary>
        public LinesView()
        {
        }

        /// <summary>
        /// Instantiate with lines.
        /// </summary>
        /// <param name="lines">Lines.</param>
        public LinesView(IEnumerable<StyledText>? lines)
        {
            if (lines != null) _Lines = lines.ToList();
        }

        /// <summary>
        /// Replace the lines with plain text lines.
        /// </summary>
        /// <param name="lines">Lines.</param>
        public void SetText(IEnumerable<string>? lines)
        {
            _Lines = (lines ?? Enumerable.Empty<string>()).Select(l => (StyledText)Text.From(TuiText.Plain(l))).ToList();
        }

        /// <summary>
        /// The lines as plain text, joined with newlines.
        /// </summary>
        /// <returns>Text.</returns>
        public string PlainText()
        {
            return String.Join("\n", _Lines.Select(l => l.ToPlainString()));
        }

        /// <inheritdoc />
        public Size Measure(Size available)
        {
            int width = _Lines.Count > 0 ? _Lines.Max(l => l.Width) : 0;
            return new Size(Math.Min(available.Width, width), Math.Min(available.Height, _Lines.Count));
        }

        /// <inheritdoc />
        public void Render(ISurface surface)
        {
            ArgumentNullException.ThrowIfNull(surface);
            for (int i = 0; i < _Lines.Count && i < surface.Size.Height; i++)
                surface.DrawStyledText(0, i, _Lines[i]);
        }
    }
}
