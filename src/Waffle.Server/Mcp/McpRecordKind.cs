namespace Waffle.Server.Mcp
{
    using System;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// A kind of record that the tools for single records read or delete.
    /// </summary>
    internal sealed class McpRecordKind
    {
        private readonly string _Title = "name";

        /// <summary>
        /// Name of the kind, such as <c>judge</c>.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// The kind in a sentence, such as <c>judge</c> or <c>access key</c>.
        /// </summary>
        public string Words { get; }

        /// <summary>
        /// Lowest role that may read one.
        /// </summary>
        public RoleEnum ReadRole { get; }

        /// <summary>
        /// Read one.
        /// </summary>
        public Func<McpCall, string, Task<JsonObject>> Read { get; }

        /// <summary>
        /// Lowest role that may delete one.
        /// </summary>
        public RoleEnum DeleteRole { get; }

        /// <summary>
        /// Delete one. Null when none can be deleted.
        /// </summary>
        public Func<McpCall, string, Task>? Delete { get; }

        /// <summary>
        /// Field that names a record for people.
        /// </summary>
        public string Title
        {
            get { return _Title; }
            init { _Title = Require.NotBlank(value, nameof(Title)); }
        }

        /// <summary>
        /// What is lost with the record, as the end of a sentence. Null when nothing else is.
        /// </summary>
        public string? Loss { get; init; } = null;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="name">Name of the kind.</param>
        /// <param name="words">The kind in a sentence.</param>
        /// <param name="readRole">Lowest role that may read one.</param>
        /// <param name="read">Read one.</param>
        /// <param name="deleteRole">Lowest role that may delete one.</param>
        /// <param name="delete">Delete one, or null.</param>
        public McpRecordKind(string name, string words, RoleEnum readRole, Func<McpCall, string, Task<JsonObject>> read, RoleEnum deleteRole = RoleEnum.TenantAdministrator, Func<McpCall, string, Task>? delete = null)
        {
            Name = Require.NotBlank(name, nameof(name));
            Words = Require.NotBlank(words, nameof(words));
            ReadRole = Require.Defined(readRole, nameof(readRole));
            Read = Require.NotNull(read, nameof(read));
            DeleteRole = Require.Defined(deleteRole, nameof(deleteRole));
            Delete = delete;
        }
    }
}
