namespace Waffle.Server.Mcp
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Server.Core;
    using Waffle.Server.Mcp.Tools;

    /// <summary>
    /// Every tool with its role, parameters and handler.
    /// </summary>
    internal static class McpToolTable
    {
        /// <summary>
        /// Every tool, grouped.
        /// </summary>
        public static IReadOnlyList<McpTool> All { get; } = new IEnumerable<McpTool>[]
        {
            IdentityTools.All(), RecordTools.All(), CatalogTools.All(), CatalogAdminTools.All(), TestTools.All(), PackTools.All(), SubjectTools.All(), SubjectAdminTools.All(), RunTools.All(), RunAdminTools.All(),
            ResultTools.All(), TraceTools.All(), AnalysisTools.All(), AnalysisAdminTools.All(), TransferTools.All(), AdministrationTools.All()
        }.SelectMany(t => t).ToList();

        /// <summary>
        /// Find a tool.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>Tool, or null.</returns>
        public static McpTool? Find(string name)
        {
            Require.NotNull(name, nameof(name));
            return All.FirstOrDefault(t => String.Equals(t.Name, name, StringComparison.Ordinal));
        }
    }
}
