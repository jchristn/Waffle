namespace Waffle.Server.Core.Errors
{
    using System;

    /// <summary>
    /// A value of one field is missing or not allowed.
    /// </summary>
    public class FieldException : ArgumentException
    {
        /// <summary>
        /// Name of the property.
        /// </summary>
        public string Field { get; }

        /// <summary>
        /// Stable code: <c>required</c>, <c>invalid</c>, <c>outOfRange</c>, <c>tooLong</c>, <c>unknown</c> or <c>notFound</c>.
        /// </summary>
        public string Code { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="field">Name of the property.</param>
        /// <param name="code">Stable code.</param>
        /// <param name="message">English message.</param>
        public FieldException(string field, string code, string message) : base(message ?? throw new ArgumentNullException(nameof(message)))
        {
            ArgumentNullException.ThrowIfNull(field);
            ArgumentNullException.ThrowIfNull(code);
            Field = field;
            Code = code;
        }
    }
}
