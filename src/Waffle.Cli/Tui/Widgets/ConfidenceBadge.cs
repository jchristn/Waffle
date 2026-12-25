namespace Waffle.Cli.Tui.Widgets
{
    using System;
    using TUIKit;
    using TUIKit.Widgets;
    using Waffle.Reporting;

    /// <summary>
    /// A badge for a confidence label: High (success), Medium (info), Low (warning), Insufficient (error). The text
    /// names the label, so it reads without color. Not thread safe; use it from the UI loop.
    /// </summary>
    public class ConfidenceBadge : IWidget
    {
        private readonly Badge _Badge;

        /// <summary>
        /// The label shown.
        /// </summary>
        public ConfidenceLabelEnum Label { get; }

        /// <summary>
        /// Instantiate the badge.
        /// </summary>
        /// <param name="label">Confidence label.</param>
        public ConfidenceBadge(ConfidenceLabelEnum label)
        {
            Label = CliGuard.Defined(label, nameof(label));
            _Badge = new Badge(TextFor(label), VariantFor(label));
        }

        /// <summary>
        /// The badge variant for a label.
        /// </summary>
        /// <param name="label">Label.</param>
        /// <returns>Variant.</returns>
        public static BadgeVariant VariantFor(ConfidenceLabelEnum label)
        {
            CliGuard.Defined(label, nameof(label));
            switch (label)
            {
                case ConfidenceLabelEnum.High: return BadgeVariant.Success;
                case ConfidenceLabelEnum.Medium: return BadgeVariant.Info;
                case ConfidenceLabelEnum.Low: return BadgeVariant.Warning;
                default: return BadgeVariant.Error;
            }
        }

        /// <summary>
        /// The badge text for a label.
        /// </summary>
        /// <param name="label">Label.</param>
        /// <returns>For example High.</returns>
        public static string TextFor(ConfidenceLabelEnum label)
        {
            CliGuard.Defined(label, nameof(label));
            return label.ToString();
        }

        /// <summary>
        /// The badge as styled text, for table cells.
        /// </summary>
        /// <param name="label">Label.</param>
        /// <returns>Styled text.</returns>
        public static StyledText ToStyledText(ConfidenceLabelEnum label)
        {
            CliGuard.Defined(label, nameof(label));
            StyledText text = Text.From("[" + TextFor(label) + "]");
            switch (label)
            {
                case ConfidenceLabelEnum.High: return text.Green();
                case ConfidenceLabelEnum.Medium: return text.Cyan();
                case ConfidenceLabelEnum.Low: return text.Yellow();
                default: return text.Red();
            }
        }

        /// <inheritdoc />
        public Size Measure(Size available)
        {
            return _Badge.Measure(available);
        }

        /// <inheritdoc />
        public void Render(ISurface surface)
        {
            ArgumentNullException.ThrowIfNull(surface);
            _Badge.Render(surface);
        }
    }
}
