namespace Waffle.Configuration
{
    /// <summary>
    /// A scope and its name, for example Dimension and safety.
    /// </summary>
    public class SettingScopeRef
    {
        /// <summary>
        /// Scope.
        /// </summary>
        public SettingScopeEnum Scope { get; }

        /// <summary>
        /// Name.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="scope">Scope.</param>
        /// <param name="name">Name.</param>
        public SettingScopeRef(SettingScopeEnum scope, string name)
        {
            Scope = Guard.Defined(scope, nameof(scope));
            Name = Guard.NotNull(name, nameof(name));
        }
    }
}
