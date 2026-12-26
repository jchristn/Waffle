namespace Waffle.Server.Core.Transfer
{
    using System;
    using System.Text;
    using System.Text.Json;
    using Waffle.Comparison;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Comparison = Waffle.Server.Core.Models.Comparison;

    /// <summary>
    /// A comparison as a file. It holds scores, names and settings, and no conversations or evidence.
    /// </summary>
    public sealed class ComparisonFile
    {
        /// <summary>
        /// Download name.
        /// </summary>
        public string FileName { get; }

        /// <summary>
        /// Media type.
        /// </summary>
        public string ContentType { get; }

        /// <summary>
        /// Content in UTF-8.
        /// </summary>
        public byte[] Content { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="comparison">Comparison with its report. Not null.</param>
        /// <param name="format">Format.</param>
        /// <exception cref="ArgumentNullException">The comparison is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The format is unknown.</exception>
        /// <exception cref="ServerException"><c>invalidState</c>: the comparison has no report.</exception>
        public ComparisonFile(Comparison comparison, ExportFormatEnum format)
        {
            Require.NotNull(comparison, nameof(comparison));
            Require.Defined(format, nameof(format));
            if (comparison.Report == null || comparison.Report.Value.ValueKind != JsonValueKind.Object) throw new ServerException(ErrorCodes.InvalidState, "The comparison has no report.");
            ComparisonReport report = ComparisonWriter.FromJson(comparison.Report.Value.GetRawText());
            bool markdown = format == ExportFormatEnum.Markdown;
            FileName = ExportNames.From(comparison.Name, "comparison") + (markdown ? ".md" : ".json");
            ContentType = markdown ? "text/markdown; charset=utf-8" : "application/json; charset=utf-8";
            Content = Encoding.UTF8.GetBytes(markdown ? ComparisonWriter.ToMarkdown(report) : ComparisonWriter.ToJson(report));
        }
    }
}
