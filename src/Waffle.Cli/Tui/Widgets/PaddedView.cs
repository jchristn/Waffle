namespace Waffle.Cli.Tui.Widgets
{
    using System;
    using TUIKit;
    using TUIKit.Input;
    using TUIKit.Rendering;
    using TUIKit.Theming;
    using TUIKit.Widgets;

    /// <summary>
    /// A widget that takes no focus, drawn with a column of space on each side. Create through <see cref="Pad.Of"/>.
    /// </summary>
    public class PaddedView : IWidget, IMouseAware, IThemeable, IHideable
    {
        /// <summary>
        /// The wrapped widget.
        /// </summary>
        public IWidget Inner { get; }

        /// <summary>
        /// Wrap a widget.
        /// </summary>
        /// <param name="inner">Widget. Not null.</param>
        /// <exception cref="ArgumentNullException">Inner is null.</exception>
        public PaddedView(IWidget inner)
        {
            ArgumentNullException.ThrowIfNull(inner);
            Inner = inner;
        }

        /// <inheritdoc />
        public bool IsVisible
        {
            get { return !(Inner is IHideable h) || h.IsVisible; }
        }

        /// <inheritdoc />
        public Size Measure(Size available)
        {
            int pad = Pad.Columns * 2;
            Size inner = Inner.Measure(new Size(Math.Max(0, available.Width - pad), available.Height));
            return new Size(Math.Min(available.Width, inner.Width + pad), inner.Height);
        }

        /// <inheritdoc />
        public void Render(ISurface surface)
        {
            ArgumentNullException.ThrowIfNull(surface);
            Inner.Render(new SurfaceView(surface, ContentRect(surface.Size.Width, surface.Size.Height)));
        }

        /// <inheritdoc />
        public bool HandleMouse(MouseEvent mouse)
        {
            ArgumentNullException.ThrowIfNull(mouse);
            if (!(Inner is IMouseAware aware)) return false;
            return aware.HandleMouse(new MouseEvent(mouse.Kind, mouse.Button, Math.Max(0, mouse.X - Pad.Columns), mouse.Y, mouse.Modifiers, mouse.ClickCount));
        }

        /// <inheritdoc />
        public void ApplyTheme(Theme theme)
        {
            CliGuard.NotNull(theme, nameof(theme));
            if (Inner is IThemeable themeable) themeable.ApplyTheme(theme);
        }

        /// <summary>
        /// The area the wrapped widget draws in.
        /// </summary>
        /// <param name="width">Outer width.</param>
        /// <param name="height">Outer height.</param>
        /// <returns>Rectangle.</returns>
        public static Rect ContentRect(int width, int height)
        {
            // Too narrow to spare the columns: draw without them rather than not at all.
            if (width <= Pad.Columns * 2 + 1) return new Rect(0, 0, Math.Max(0, width), Math.Max(0, height));
            return new Rect(Pad.Columns, 0, width - Pad.Columns * 2, Math.Max(0, height));
        }
    }
}
