namespace Waffle.Generators.Code
{
    using System;
    /// <summary>
    /// One planted change a function shape supports: a key and the bug category it belongs to.
    /// </summary>
    public class CodeMutation
    {
        private string _Key = "";
        private string _Category = "";

        /// <summary>
        /// Key, unique within the shape.
        /// </summary>
        public string Key
        {
            get { return _Key; }
            set { _Key = value ?? ""; }
        }

        /// <summary>
        /// Bug category, one of CodeBugCategories.All.
        /// </summary>
        public string Category
        {
            get { return _Category; }
            set { _Category = value ?? ""; }
        }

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
            ArgumentNullException.ThrowIfNull(key);
            ArgumentNullException.ThrowIfNull(category);
            Key = key;
            Category = category;
        }
    }
}
