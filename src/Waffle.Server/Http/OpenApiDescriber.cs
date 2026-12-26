namespace Waffle.Server.Http
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using System.Text.RegularExpressions;
    using System.Xml.Linq;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// Describes the routes and their types in OpenAPI. Types, limits and descriptions come from the code, so the document
    /// cannot drift from it.
    /// </summary>
    public static class OpenApiDescriber
    {
        private static readonly string[] _CommonErrors = new string[] { ErrorCodes.NotAuthenticated, ErrorCodes.AccessDenied, ErrorCodes.TenantNotFound, ErrorCodes.InternalError, ErrorCodes.DatabaseUnavailable, ErrorCodes.ShuttingDown };
        private static readonly NullabilityInfoContext _Nullability = new NullabilityInfoContext();
        private static readonly Lazy<Dictionary<string, string>> _Documentation = new Lazy<Dictionary<string, string>>(LoadDocumentation);
        private static readonly object _Lock = new object();

        /// <summary>
        /// Settings of the document, with the schema of every type.
        /// </summary>
        /// <param name="version">Server version.</param>
        /// <returns>Settings.</returns>
        public static OpenApiSettings Settings(string version)
        {
            OpenApiSettings ret = new OpenApiSettings("Waffle", Require.NotBlank(version, nameof(version)));
            ret.DocumentPath = "/openapi.json";
            ret.EnableSwaggerUi = false;
            ret.IncludePreAuthRoutes = true;
            ret.IncludePostAuthRoutes = false;
            ret.Info.Description = "Runs evaluations of models and agents, and stores their results.";
            ret.Tags = RouteTable.All.Select(r => r.Area).Distinct().Select(a => new OpenApiTag { Name = a }).ToList();
            ret.SecuritySchemes = new Dictionary<string, OpenApiSecurityScheme>
            {
                { "bearer", new OpenApiSecurityScheme { Type = "http", Scheme = "bearer", Description = "Session token, or access key and secret key joined with a colon." } },
                { "accessKey", new OpenApiSecurityScheme { Type = "apiKey", In = "header", Name = "x-access-key", Description = "Access key. Needs x-secret-key too." } },
                { "secretKey", new OpenApiSecurityScheme { Type = "apiKey", In = "header", Name = "x-secret-key", Description = "Secret key." } }
            };
            lock (_Lock) ret.Schemas = Schemas();
            return ret;
        }

        /// <summary>
        /// Describe a route.
        /// </summary>
        /// <param name="route">Route.</param>
        /// <returns>Metadata.</returns>
        public static OpenApiRouteMetadata Describe(ApiRoute route)
        {
            Require.NotNull(route, nameof(route));
            OpenApiRouteMetadata ret = OpenApiRouteMetadata.Create(Summary(route), route.Area);
            ret.OperationId = OperationId(route);
            ret.Description = (route.Description.Substring(ret.Summary!.Length) + (route.Role == null ? " No sign-in needed." : " Needs the role " + ServerJson.EnumText(route.Role.Value) + ".")).Trim();
            if (route.Role != null) ret.Security = new List<string> { "bearer", "accessKey", "secretKey" };
            foreach (Match match in Regex.Matches(route.Path, @"\{(\w+)\}")) ret.WithParameter(OpenApiParameterMetadata.Path(match.Groups[1].Value, "Record id.", OpenApiSchemaMetadata.String()));
            if (route.QueryType != null)
            {
                foreach (KeyValuePair<string, PropertyInfo> item in QueryBinder.Properties(route.QueryType))
                {
                    lock (_Lock) ret.WithParameter(OpenApiParameterMetadata.Query(item.Key, Text(item.Value) ?? item.Key, false, Schema(item.Value.PropertyType, false)));
                }
            }
            if (route.Role != null) ret.WithParameter(OpenApiParameterMetadata.Query(QueryBinder.TenantParameter, "Tenant to work in. For system administrators.", false, OpenApiSchemaMetadata.String()));
            if (route.BodyType != null) ret.WithRequestBody(OpenApiRequestBodyMetadata.Json(OpenApiSchemaMetadata.CreateRef(Name(route.BodyType)), route.BodyType.Name, false));
            if (route.BodyMediaType != null)
            {
                ret.WithRequestBody(new OpenApiRequestBodyMetadata { Required = true, Description = "File.", Content = new Dictionary<string, OpenApiMediaTypeMetadata> { { route.BodyMediaType, new OpenApiMediaTypeMetadata { Schema = OpenApiSchemaMetadata.String("binary") } } } });
            }
            if (route.ResponseType != null) ret.WithResponse(route.Status, OpenApiResponseMetadata.Json("Success.", OpenApiSchemaMetadata.CreateRef(Name(route.ResponseType))));
            else if (route.ResponseMediaType != null) ret.WithResponse(route.Status, OpenApiResponseMetadata.Binary("Success.", route.ResponseMediaType));
            else ret.WithResponse(route.Status, OpenApiResponseMetadata.Create("Success. No body."));
            IEnumerable<string> errors = route.Role == null ? route.Errors : route.Errors.Concat(_CommonErrors);
            if (route.QueryType != null || route.BodyType != null) errors = errors.Append(ErrorCodes.ValidationFailed);
            if (route.BodyType != null) errors = errors.Append(ErrorCodes.InvalidJson).Append(ErrorCodes.TooLarge);
            foreach (IGrouping<int, string> group in errors.Distinct().GroupBy(e => ErrorCodes.Statuses[e]).OrderBy(g => g.Key))
            {
                ret.WithResponse(group.Key, OpenApiResponseMetadata.Json(String.Join(", ", group) + ".", OpenApiSchemaMetadata.CreateRef(nameof(ErrorResponse))));
            }
            return ret;
        }

        /// <summary>
        /// Name of a type in the document.
        /// </summary>
        /// <param name="type">Type.</param>
        /// <returns>Name.</returns>
        public static string Name(Type type)
        {
            Require.NotNull(type, nameof(type));
            if (type.IsGenericType) return "EnumerationResultOf" + Name(type.GetGenericArguments()[0]);
            return type.IsEnum && type.Name.EndsWith("Enum", StringComparison.Ordinal) ? type.Name.Substring(0, type.Name.Length - 4) : type.Name;
        }

        /// <summary>
        /// First sentence of a route's description. The description in the document has the rest, so nothing is said twice.
        /// </summary>
        private static string Summary(ApiRoute route)
        {
            int end = route.Description.IndexOf(". ", StringComparison.Ordinal);
            return end < 0 ? route.Description : route.Description.Substring(0, end + 1);
        }

        private static string OperationId(ApiRoute route)
        {
            string path = route.Path.StartsWith("/api/v1/", StringComparison.Ordinal) ? route.Path.Substring(8) : route.Path;
            string name = String.Concat(path.Split('/', '-', '.').Where(p => p.Length > 0).Select(p => p.StartsWith('{') ? "By" + Char.ToUpperInvariant(p[1]) + p.Substring(2, p.Length - 3) : Char.ToUpperInvariant(p[0]) + p.Substring(1)));
            return route.Method.ToLowerInvariant() + name;
        }

        private static Dictionary<string, OpenApiSchemaMetadata> Schemas()
        {
            Dictionary<string, OpenApiSchemaMetadata> ret = new Dictionary<string, OpenApiSchemaMetadata>();
            Queue<Type> open = new Queue<Type>(RouteTable.All.SelectMany(r => new Type?[] { r.BodyType, r.ResponseType }).OfType<Type>().Append(typeof(ErrorResponse)));
            while (open.Count > 0)
            {
                Type type = open.Dequeue();
                if (ret.ContainsKey(Name(type))) continue;
                OpenApiSchemaMetadata schema = new OpenApiSchemaMetadata { Description = Clean(_Documentation.Value.GetValueOrDefault("T:" + Key(type))) };
                ret[Name(type)] = schema;
                if (type.IsEnum)
                {
                    schema.Type = "string";
                    schema.Enum = Enum.GetNames(type).Select(n => (object)JsonNamingPolicy.CamelCase.ConvertName(n)).ToList();
                    continue;
                }
                bool request = type.Namespace == typeof(EnumerationQuery).Namespace;
                schema.Type = "object";
                schema.Properties = new Dictionary<string, OpenApiSchemaMetadata>();
                schema.Required = new List<string>();
                foreach (PropertyInfo property in type.GetProperties().Where(p => p.GetCustomAttribute<JsonIgnoreAttribute>() == null))
                {
                    string name = JsonNamingPolicy.CamelCase.ConvertName(property.Name);
                    bool nullable = Nullable.GetUnderlyingType(property.PropertyType) != null || _Nullability.Create(property).ReadState == NullabilityState.Nullable;
                    OpenApiSchemaMetadata field = Schema(property.PropertyType, nullable);
                    if (field.Ref == null) field.Description = Text(property);
                    schema.Properties[name] = field;
                    // Every field is present in a response. Requests check what they need themselves.
                    if (!request) schema.Required.Add(name);
                    foreach (Type used in Used(property.PropertyType)) open.Enqueue(used);
                }
                if (schema.Required.Count < 1) schema.Required = null;
            }
            return ret;
        }

        private static IEnumerable<Type> Used(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            if (type.IsGenericType) return type.GetGenericArguments().SelectMany(Used);
            return type.IsEnum || (type.IsClass && type.Assembly == typeof(ServerJson).Assembly) ? new List<Type> { type } : new List<Type>();
        }

        private static OpenApiSchemaMetadata Schema(Type type, bool nullable)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            OpenApiSchemaMetadata ret;
            if (type == typeof(string)) ret = OpenApiSchemaMetadata.String();
            else if (type == typeof(bool)) ret = OpenApiSchemaMetadata.Boolean();
            else if (type == typeof(int)) ret = OpenApiSchemaMetadata.Integer("int32");
            else if (type == typeof(long)) ret = OpenApiSchemaMetadata.Integer("int64");
            else if (type == typeof(double) || type == typeof(decimal)) ret = OpenApiSchemaMetadata.Number("double");
            else if (type == typeof(DateTime)) ret = OpenApiSchemaMetadata.String("date-time");
            else if (type == typeof(JsonElement)) return new OpenApiSchemaMetadata();
            else if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)) ret = OpenApiSchemaMetadata.CreateArray(Schema(type.GetGenericArguments()[0], false));
            else if (type.IsGenericType) ret = new OpenApiSchemaMetadata { Type = "object" };
            else return OpenApiSchemaMetadata.CreateRef(Name(type));
            if (nullable) ret.Nullable = true;
            return ret;
        }

        private static string Key(Type type)
        {
            return (type.IsGenericType ? type.GetGenericTypeDefinition().FullName : type.FullName) ?? type.Name;
        }

        private static string? Text(PropertyInfo property)
        {
            return Clean(_Documentation.Value.GetValueOrDefault("P:" + Key(property.DeclaringType!) + "." + property.Name));
        }

        private static string? Clean(string? text)
        {
            return text == null ? null : Regex.Replace(text, @"\s+", " ").Trim();
        }

        private static Dictionary<string, string> LoadDocumentation()
        {
            // The compiler writes the comments next to the assembly. Without that file the document has no field descriptions.
            string path = Path.ChangeExtension(typeof(ServerJson).Assembly.Location, ".xml");
            Dictionary<string, string> ret = new Dictionary<string, string>();
            if (!File.Exists(path)) return ret;
            foreach (XElement member in XDocument.Load(path).Descendants("member")) ret[(string)member.Attribute("name")!] = member.Element("summary")?.Value ?? "";
            return ret;
        }
    }
}
