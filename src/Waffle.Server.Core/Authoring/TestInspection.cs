namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Problems and warnings of a test, each once and at most 100 of either.
    /// </summary>
    internal sealed class TestInspection
    {
        private const int _Max = 100;
        private const int _MaxValue = 500;

        /// <summary>
        /// What must be repaired.
        /// </summary>
        internal List<FieldError> Problems { get; } = new List<FieldError>();

        /// <summary>
        /// What is probably not meant.
        /// </summary>
        internal List<FieldError> Warnings { get; } = new List<FieldError>();

        /// <summary>
        /// Add a problem.
        /// </summary>
        /// <param name="field">Place in the request.</param>
        /// <param name="code">Code.</param>
        /// <param name="message">English sentence.</param>
        /// <param name="parameters">Names and values in turn. Long values are cut.</param>
        internal void Problem(string field, string code, string message, params string[] parameters)
        {
            Add(Problems, field, code, message, parameters);
        }

        /// <summary>
        /// Add a warning.
        /// </summary>
        /// <param name="field">Place in the request.</param>
        /// <param name="code">Code.</param>
        /// <param name="message">English sentence.</param>
        /// <param name="parameters">Names and values in turn. Long values are cut.</param>
        internal void Warning(string field, string code, string message, params string[] parameters)
        {
            Add(Warnings, field, code, message, parameters);
        }

        private static void Add(List<FieldError> list, string field, string code, string message, string[] parameters)
        {
            Require.NotNull(field, nameof(field));
            Require.NotBlank(code, nameof(code));
            Require.NotNull(message, nameof(message));
            Require.NotNull(parameters, nameof(parameters));
            if (parameters.Length % 2 != 0) throw new ArgumentException("Every name needs a value.", nameof(parameters));
            message = Cut(message);
            if (list.Count >= _Max || list.Any(p => p.Field == field && p.Code == code && p.Message == message)) return;
            FieldError ret = new FieldError { Field = field, Code = code, Message = message };
            for (int i = 0; i < parameters.Length; i += 2) ret.Parameters[parameters[i]] = Cut(parameters[i + 1]);
            list.Add(ret);
        }

        private static string Cut(string value)
        {
            if (value.Length <= _MaxValue) return value;
            // Half of a surrogate pair is not valid text.
            return value.Substring(0, Char.IsHighSurrogate(value[_MaxValue - 1]) ? _MaxValue - 1 : _MaxValue) + "...";
        }
    }
}
