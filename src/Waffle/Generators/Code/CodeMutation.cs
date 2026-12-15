namespace Waffle.Generators.Code
{
    /// <summary>
    /// One planted change a function shape supports: a key and the bug category it belongs to.
    /// </summary>
    public class CodeMutation
    {
        /// <summary>
        /// Key, unique within the shape.
        /// </summary>
        public string Key { get; set; } = "";

        /// <summary>
        /// Bug category, one of CodeBugCategories.All.
        /// </summary>
        public string Category { get; set; } = "";

        /// <summary>
        /// Instantiate.
        /// </summary>
        public CodeMutation()
        {
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="key">Key.</param>
        /// <param name="category">Category.</param>
        public CodeMutation(string key, string category)
        {
            Key = key;
            Category = category;
        }
    }
}
