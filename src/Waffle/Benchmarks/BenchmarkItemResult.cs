namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;

    /// <summary>
    /// What happened with one item. Not thread safe.
    /// </summary>
    public sealed class BenchmarkItemResult
    {
        private string _Id = "";
        private string _Category = "";
        private List<BenchmarkCheck>? _Checks = null;
        private List<ToolCall>? _ToolCalls = null;
        private double? _Points = null;
        private long? _InputTokens = null;
        private long? _OutputTokens = null;
        private double _DurationMs = 0;

        /// <summary>
        /// Identifier of the item in the data set.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Guard.NotNull(value); }
        }

        /// <summary>
        /// Category, or empty.
        /// </summary>
        public string Category
        {
            get { return _Category; }
            set { _Category = Guard.NotNull(value); }
        }

        /// <summary>
        /// Reply of the model, or null when there was none or when the benchmark is confidential.
        /// </summary>
        public string? Response { get; set; } = null;

        /// <summary>
        /// Calls of the model, or null when the benchmark has no tools.
        /// </summary>
        public List<ToolCall>? ToolCalls
        {
            get { return _ToolCalls; }
            set { _ToolCalls = value == null ? null : Guard.NoNulls(value); }
        }

        /// <summary>
        /// Whether the item is solved in full.
        /// </summary>
        public bool Correct { get; set; } = false;

        /// <summary>
        /// Points from 0 to 1, or null when an item is only right or wrong.
        /// </summary>
        public double? Points
        {
            get { return _Points; }
            set { _Points = Guard.Fraction(value); }
        }

        /// <summary>
        /// Correct answer, or null when the item has instructions instead.
        /// </summary>
        public string? Expected { get; set; } = null;

        /// <summary>
        /// Answer that was read from the reply, or null when none was found.
        /// </summary>
        public string? Extracted { get; set; } = null;

        /// <summary>
        /// Name of the rule that found the answer, or null.
        /// </summary>
        public string? ExtractedBy { get; set; } = null;

        /// <summary>
        /// Instructions of the item, or null.
        /// </summary>
        public List<BenchmarkCheck>? Checks
        {
            get { return _Checks; }
            set { _Checks = value == null ? null : Guard.NoNulls(value); }
        }

        /// <summary>
        /// Why the model stopped, as the provider said it.
        /// </summary>
        public string? FinishReason { get; set; } = null;

        /// <summary>
        /// Whether the reply was cut off at the output limit.
        /// </summary>
        public bool Truncated { get; set; } = false;

        /// <summary>
        /// Whether the reply had no text.
        /// </summary>
        public bool Empty { get; set; } = false;

        /// <summary>
        /// Input tokens as reported, or null.
        /// </summary>
        public long? InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens as reported, reasoning included, or null.
        /// </summary>
        public long? OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Duration in milliseconds, retries included.
        /// </summary>
        public double DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Why the item was left out, or null. The prompt did not fit the context window of the endpoint, so a reply would say nothing about the model.
        /// Such an item is neither scored nor kept with a reply.
        /// </summary>
        public string? LeftOut { get; set; } = null;

        /// <summary>
        /// Why the request failed, or null. An item with an error is not scored.
        /// </summary>
        public string? Error { get; set; } = null;
    }
}
