namespace Waffle.Cli.Tui.Widgets
{
    using System;
    using System.Collections.Generic;
    using TUIKit.Input;
    using TUIKit.Widgets;

    /// <summary>
    /// A focusable widget drawn with a column of space on each side; it forwards keys, focus, paste and hints to the
    /// widget. Create through <see cref="Pad.Of"/>.
    /// </summary>
    public class PaddedLeaf : PaddedView, IFocusable, IFocusAware, IKeyHintSource, IFocusStop, IEnableable, IPasteTarget
    {
        /// <summary>
        /// Wrap a focusable widget.
        /// </summary>
        /// <param name="inner">Widget. Not null.</param>
        public PaddedLeaf(IWidget inner) : base(inner)
        {
        }

        /// <inheritdoc />
        public bool IsFocusStop
        {
            get { return !(Inner is IFocusStop s) || s.IsFocusStop; }
        }

        /// <inheritdoc />
        public bool IsEnabled
        {
            get { return !(Inner is IEnableable e) || e.IsEnabled; }
            set { if (Inner is IEnableable e) e.IsEnabled = value; }
        }

        /// <inheritdoc />
        public bool HandleKey(KeyEvent key)
        {
            return Inner is IFocusable f && f.HandleKey(key);
        }

        /// <inheritdoc />
        public void OnFocusChanged(bool focused)
        {
            if (Inner is IFocusAware aware) aware.OnFocusChanged(focused);
        }

        /// <inheritdoc />
        public IReadOnlyList<KeyHint>? GetKeyHints()
        {
            return Inner is IKeyHintSource source ? source.GetKeyHints() : null;
        }

        /// <inheritdoc />
        public bool HandlePaste(string text)
        {
            CliGuard.NotNull(text, nameof(text));
            return Inner is IPasteTarget target && target.HandlePaste(text);
        }
    }
}
