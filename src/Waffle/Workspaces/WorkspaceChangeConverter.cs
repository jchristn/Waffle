namespace Waffle.Workspaces
{
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Writes change kinds in camelCase, such as added.
    /// </summary>
    public class WorkspaceChangeConverter : JsonStringEnumConverter<WorkspaceChangeEnum>
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        public WorkspaceChangeConverter() : base(JsonNamingPolicy.CamelCase, false)
        {
        }
    }
}
