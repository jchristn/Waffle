namespace Waffle.Server.Core.Errors
{
    using System;
    using System.Collections.Generic;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// A failure with a stable code that clients can act on.
    /// </summary>
    public class ServerException : Exception
    {
        /// <summary>
        /// Stable code, one of <see cref="ErrorCodes"/>.
        /// </summary>
        public string Code { get; }

        /// <summary>
        /// HTTP status.
        /// </summary>
        public int Status { get; }

        /// <summary>
        /// Values for a translated message.
        /// </summary>
        public Dictionary<string, string> Parameters { get; } = new Dictionary<string, string>();

        /// <summary>
        /// Problems with single fields.
        /// </summary>
        public List<FieldError> Fields { get; } = new List<FieldError>();

        /// <summary>
        /// Seconds after which a retry makes sense. Null when it does not.
        /// </summary>
        public int? RetryAfterSeconds { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="code">Stable code, one of <see cref="ErrorCodes"/>.</param>
        /// <param name="message">English message.</param>
        /// <param name="status">HTTP status, 400 to 599. Null uses the usual status of the code.</param>
        /// <param name="retryAfterSeconds">Seconds after which a retry makes sense, 1 or more.</param>
        /// <param name="inner">Cause.</param>
        public ServerException(string code, string message, int? status = null, int? retryAfterSeconds = null, Exception? inner = null) : base(message ?? throw new ArgumentNullException(nameof(message)), inner)
        {
            Code = Require.NotBlank(code, nameof(code));
            Status = Require.Range(status, 400, 599, nameof(status)) ?? (ErrorCodes.Statuses.TryGetValue(code, out int known) ? known : 500);
            RetryAfterSeconds = retryAfterSeconds == null ? null : Math.Max(retryAfterSeconds.Value, 1);
        }

        /// <summary>
        /// Add a value for a translated message.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="value">Value. Null is stored as empty text.</param>
        /// <returns>This exception.</returns>
        public ServerException With(string name, string? value)
        {
            Require.NotBlank(name, nameof(name));
            Parameters[name] = value ?? "";
            return this;
        }

        /// <summary>
        /// Add a problem with a field.
        /// </summary>
        /// <param name="field">Field in camel case.</param>
        /// <param name="code">Stable code.</param>
        /// <param name="message">English message.</param>
        /// <param name="parameter">Name of a value for a translated message, or null for none.</param>
        /// <param name="value">That value. Null is stored as empty text.</param>
        /// <returns>This exception.</returns>
        public ServerException Field(string field, string code, string message, string? parameter = null, string? value = null)
        {
            Require.NotNull(field, nameof(field));
            Require.NotNull(code, nameof(code));
            Require.NotNull(message, nameof(message));
            if (parameter != null) Require.NotBlank(parameter, nameof(parameter));
            FieldError problem = new FieldError { Field = field, Code = code, Message = message };
            if (parameter != null) problem.Parameters[parameter] = value ?? "";
            Fields.Add(problem);
            return this;
        }

        /// <summary>
        /// A record that does not exist in the caller's tenant.
        /// </summary>
        /// <param name="kind">Kind of record.</param>
        /// <param name="id">Id asked for.</param>
        /// <returns>Exception.</returns>
        public static ServerException NotFound(string kind, string? id)
        {
            Require.NotNull(kind, nameof(kind));
            return new ServerException(ErrorCodes.NotFound, "No such " + kind + ".").With("kind", kind).With("id", id);
        }

        /// <summary>
        /// A request with one bad field.
        /// </summary>
        /// <param name="field">Field in camel case.</param>
        /// <param name="code">Stable field code.</param>
        /// <param name="message">English message.</param>
        /// <param name="parameter">Name of a value for a translated message, or null for none.</param>
        /// <param name="value">That value. Null is stored as empty text.</param>
        /// <returns>Exception.</returns>
        public static ServerException Invalid(string field, string code, string message, string? parameter = null, string? value = null)
        {
            Require.NotNull(field, nameof(field));
            Require.NotNull(code, nameof(code));
            Require.NotNull(message, nameof(message));
            return new ServerException(ErrorCodes.ValidationFailed, message).Field(field, code, message, parameter, value);
        }

        /// <summary>
        /// Work that is not possible in the current state.
        /// </summary>
        /// <param name="state">Current state in camel case.</param>
        /// <param name="message">English message.</param>
        /// <returns>Exception.</returns>
        public static ServerException InvalidState(string state, string message)
        {
            Require.NotNull(state, nameof(state));
            Require.NotNull(message, nameof(message));
            return new ServerException(ErrorCodes.InvalidState, message).With("state", state);
        }
    }
}
