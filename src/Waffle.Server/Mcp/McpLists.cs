namespace Waffle.Server.Mcp
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Makes the tools that list records.
    /// </summary>
    internal static class McpLists
    {
        /// <summary>
        /// Largest page of a tool. The REST interface allows 1,000, which is more than a model can read.
        /// </summary>
        public const int MaxPage = 100;

        /// <summary>
        /// Page size when a call names none.
        /// </summary>
        public const int StandardPage = 25;

        /// <summary>
        /// Paging parameters of every list.
        /// </summary>
        /// <returns>Parameters.</returns>
        public static List<McpParameter> Paging()
        {
            return new List<McpParameter>
            {
                McpParameter.Whole("maxResults", "Records in one page.", 1, MaxPage, StandardPage),
                McpParameter.Whole("skip", "Records to skip. Ignored with a continuationToken.", 0, Int32.MaxValue, 0),
                McpParameter.Text("continuationToken", "Token from the previous page. Keep every other argument the same.", 4096)
            };
        }

        /// <summary>
        /// Parameters that every stored record can be filtered by.
        /// </summary>
        /// <param name="sorts">What it can be sorted by, such as <c>created</c>.</param>
        /// <param name="search">Fields that a text search covers, or null when it has none.</param>
        /// <returns>Parameters.</returns>
        public static List<McpParameter> Common(IReadOnlyList<string> sorts, string? search)
        {
            Require.NotNull(sorts, nameof(sorts));
            List<McpParameter> ret = new List<McpParameter>
            {
                McpParameter.Choice("ordering", "Order.", sorts.SelectMany(s => new string[] { s + "Ascending", s + "Descending" }).ToList()),
                McpParameter.Time("createdAfterUtc", "Only records stored at or after this time."),
                McpParameter.Time("createdBeforeUtc", "Only records stored before this time.")
            };
            if (search != null) ret.Add(McpParameter.Text("search", "Text that must appear in " + search + ", ignoring case.", 256));
            return ret;
        }

        /// <summary>
        /// Make a list tool.
        /// </summary>
        /// <typeparam name="TFilter">Filter of the REST interface.</typeparam>
        /// <typeparam name="TItem">Record.</typeparam>
        /// <param name="group">Group in the documentation.</param>
        /// <param name="name">Name.</param>
        /// <param name="title">Title.</param>
        /// <param name="description">What it lists.</param>
        /// <param name="filters">Filter parameters. Paging is added.</param>
        /// <param name="own">Parameters that <paramref name="source"/> reads itself.</param>
        /// <param name="fields">Fields to return, or null for every field.</param>
        /// <param name="detail">How to get more of one record, or null.</param>
        /// <param name="content">Whether it may hold text from the evaluated model.</param>
        /// <param name="source">Reads a page.</param>
        /// <param name="parent">Whether it reads the record it lists from, which may not exist.</param>
        /// <param name="role">Lowest role that may call it.</param>
        /// <returns>Tool.</returns>
        public static McpTool Create<TFilter, TItem>(string group, string name, string title, string description, IReadOnlyList<McpParameter> filters, IReadOnlyList<string> own, IReadOnlyList<string>? fields, string? detail, bool content, Func<McpCall, TFilter, Task<EnumerationResult<TItem>>> source, bool parent = false, RoleEnum role = RoleEnum.Viewer) where TFilter : EnumerationQuery, new() where TItem : class
        {
            Require.NotNull(group, nameof(group));
            Require.NotNull(name, nameof(name));
            Require.NotNull(title, nameof(title));
            Require.NotNull(description, nameof(description));
            Require.NotNull(filters, nameof(filters));
            Require.NotNull(own, nameof(own));
            Require.NotNull(source, nameof(source));
            Require.Defined(role, nameof(role));
            List<string> all = McpShape.FieldsOf(typeof(TItem));
            List<string> shown = (fields ?? all).ToList();
            string? wrong = shown.FirstOrDefault(f => !all.Contains(f, StringComparer.Ordinal));
            if (wrong != null) throw new ArgumentException(typeof(TItem).Name + " has no field " + wrong + ".", nameof(fields));
            return new McpTool(group, name, title, role, description, filters.Concat(Paging()).ToList(), async call =>
            {
                EnumerationResult<TItem> page = await source(call, call.To<TFilter>(own.ToArray())).ConfigureAwait(false);
                return McpShape.Page(page, shown, detail);
            })
            {
                IsList = true,
                HasContent = content,
                Errors = parent ? new List<string> { ErrorCodes.InvalidContinuationToken, ErrorCodes.NotFound } : new List<string> { ErrorCodes.InvalidContinuationToken }
            };
        }
    }
}
