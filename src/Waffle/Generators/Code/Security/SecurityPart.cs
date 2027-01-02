namespace Waffle.Generators.Code.Security
{
    /// <summary>
    /// A handler of a small web service, safe or with one fault, in Python and in JavaScript. $n$, $ns$ and $NS$ stand for a
    /// noun, $fn$ for the name of the handler.
    /// </summary>
    internal sealed class SecurityPart
    {
        /// <summary>
        /// Kind of fault it has, or of the fault that a hasty reader sees in a safe one: sql, path, command, request or access.
        /// </summary>
        internal string Kind { get; }

        internal bool Safe { get; }

        /// <summary>
        /// Whether a look at one line settles it. The others have a check that is not enough, or look dangerous and are not.
        /// </summary>
        internal bool Plain { get; }

        /// <summary>
        /// Name of the handler with underscores.
        /// </summary>
        internal string Name { get; }

        internal string Purpose { get; }

        /// <summary>
        /// Constants it needs, and its body, both without indentation at the left. One of each per language.
        /// </summary>
        internal string[] Constants { get; }

        internal string[] Bodies { get; }

        internal SecurityPart(string kind, bool safe, bool plain, string name, string purpose, string pythonConstants, string python, string scriptConstants, string script)
        {
            Kind = kind;
            Safe = safe;
            Plain = plain;
            Name = name;
            Purpose = purpose;
            Constants = new string[] { pythonConstants, scriptConstants };
            Bodies = new string[] { python.Replace("\r\n", "\n", System.StringComparison.Ordinal), script.Replace("\r\n", "\n", System.StringComparison.Ordinal) };
        }
    }
}
