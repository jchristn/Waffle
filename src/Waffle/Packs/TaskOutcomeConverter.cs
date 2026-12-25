namespace Waffle.Packs
{
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Writes outcomes in camelCase, such as couldNotRun.
    /// </summary>
    public class TaskOutcomeConverter : JsonStringEnumConverter<TaskOutcomeEnum>
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        public TaskOutcomeConverter() : base(JsonNamingPolicy.CamelCase, false)
        {
        }
    }
}
