namespace Waffle.Server.Http
{
    using System;
    using System.Collections.Generic;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Describes one HTTP route.
    /// </summary>
    public sealed class ApiRoute
    {
        /// <summary>
        /// Area, used as the OpenAPI tag.
        /// </summary>
        public string Area { get; }

        /// <summary>
        /// HTTP method.
        /// </summary>
        public string Method { get; }

        /// <summary>
        /// Path template with parameters in braces.
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// Lowest role, or null when no sign-in is needed.
        /// </summary>
        public RoleEnum? Role { get; }

        /// <summary>
        /// Status of a success.
        /// </summary>
        public int Status { get; }

        /// <summary>
        /// Description.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// Error codes beyond those any route may answer with.
        /// </summary>
        public IReadOnlyList<string> Errors { get; }

        /// <summary>
        /// Type of the query parameters. Null when there are none.
        /// </summary>
        public Type? QueryType { get; init; }

        /// <summary>
        /// Type of the JSON body. Null when there is none.
        /// </summary>
        public Type? BodyType { get; init; }

        /// <summary>
        /// Media type of a body that is not JSON for a type.
        /// </summary>
        public string? BodyMediaType { get; init; }

        /// <summary>
        /// Type of the JSON response. Null when there is none.
        /// </summary>
        public Type? ResponseType { get; init; }

        /// <summary>
        /// Media type of a response that is not JSON for a type.
        /// </summary>
        public string? ResponseMediaType { get; init; }

        /// <summary>
        /// Method and path, such as <c>GET /api/v1/runs/{id}</c>.
        /// </summary>
        public string Key
        {
            get { return Method + " " + Path; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="area">Area.</param>
        /// <param name="method">HTTP method.</param>
        /// <param name="path">Path template.</param>
        /// <param name="role">Lowest role, or null.</param>
        /// <param name="status">Status of a success, 200 to 299.</param>
        /// <param name="description">Description.</param>
        /// <param name="errors">Error codes.</param>
        public ApiRoute(string area, string method, string path, RoleEnum? role, int status, string description, IReadOnlyList<string> errors)
        {
            Area = Require.NotBlank(area, nameof(area));
            Method = Require.NotBlank(method, nameof(method));
            Path = Require.NotBlank(path, nameof(path));
            Role = Require.Defined(role, nameof(role));
            Status = Require.Range(status, 200, 299, nameof(status));
            Description = Require.NotBlank(description, nameof(description));
            Errors = Require.NotNull(errors, nameof(errors));
        }
    }
}
