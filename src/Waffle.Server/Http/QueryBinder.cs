namespace Waffle.Server.Http
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Reflection;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// Fills an object from query parameters. An unknown parameter or a value of the wrong type is an error, so a mistyped
    /// filter never matches everything.
    /// </summary>
    public static class QueryBinder
    {
        /// <summary>
        /// Parameters every route accepts.
        /// </summary>
        public const string TenantParameter = "tenantId";

        /// <summary>
        /// Properties of a type that can be set from the query, by parameter name.
        /// </summary>
        /// <param name="type">Type.</param>
        /// <returns>Parameter name to property.</returns>
        public static Dictionary<string, PropertyInfo> Properties(Type type)
        {
            Require.NotNull(type, nameof(type));
            return type.GetProperties().Where(p => p.CanWrite && p.GetCustomAttribute<JsonIgnoreAttribute>() == null).ToDictionary(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name), p => p);
        }

        /// <summary>
        /// Decode a query string.
        /// </summary>
        /// <param name="query">Query without the question mark.</param>
        /// <returns>Parameters. An empty value stays an empty string.</returns>
        /// <exception cref="ServerException">A parameter is given twice.</exception>
        public static Dictionary<string, string> Parse(string? query)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
            if (String.IsNullOrEmpty(query)) return ret;
            foreach (string part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int at = part.IndexOf('=', StringComparison.Ordinal);
                string name = Uri.UnescapeDataString((at < 0 ? part : part.Substring(0, at)).Replace('+', ' '));
                string value = at < 0 ? "" : Uri.UnescapeDataString(part.Substring(at + 1).Replace('+', ' '));
                if (!ret.TryAdd(name, value)) throw ServerException.Invalid(name, "invalid", "The parameter `" + name + "` is given twice.");
            }
            return ret;
        }

        /// <summary>
        /// Fill an object.
        /// </summary>
        /// <param name="type">Type.</param>
        /// <param name="values">Parameters.</param>
        /// <returns>Object.</returns>
        /// <exception cref="ServerException">With every bad parameter.</exception>
        public static object Bind(Type type, IReadOnlyDictionary<string, string> values)
        {
            Require.NotNull(type, nameof(type));
            Require.NotNull(values, nameof(values));
            Dictionary<string, PropertyInfo> properties = Properties(type);
            object ret = Activator.CreateInstance(type)!;
            ServerException error = new ServerException(ErrorCodes.ValidationFailed, "Some query parameters are not valid.");
            foreach (KeyValuePair<string, string> item in values)
            {
                if (item.Key == TenantParameter) continue;
                if (!properties.TryGetValue(item.Key, out PropertyInfo? property))
                {
                    error.Field(item.Key, "unknown", "There is no parameter `" + item.Key + "` here.");
                    continue;
                }
                // An empty box in a form means no filter.
                if (item.Value.Length < 1) continue;
                try
                {
                    property.SetValue(ret, Convert(item.Value, Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType));
                }
                catch (TargetInvocationException e) when (e.InnerException is FieldException field)
                {
                    error.Field(item.Key, field.Code, field.Message);
                }
                catch (FormatException)
                {
                    error.Field(item.Key, "invalid", "`" + item.Key + "` has a value of the wrong type.");
                }
            }
            if (error.Fields.Count > 0) throw error;
            return ret;
        }

        private static object Convert(string value, Type type)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            if (type == typeof(string)) return value;
            if (type == typeof(bool)) return Boolean.TryParse(value, out bool flag) ? flag : throw new FormatException();
            if (type == typeof(int))
            {
                // A page size beyond the range of an integer is clamped like any other.
                if (!Int64.TryParse(value, NumberStyles.AllowLeadingSign, c, out long number)) throw new FormatException();
                return (int)Math.Clamp(number, Int32.MinValue, Int32.MaxValue);
            }
            if (type == typeof(long)) return Int64.TryParse(value, NumberStyles.AllowLeadingSign, c, out long big) ? big : throw new FormatException();
            if (type == typeof(double)) return Double.TryParse(value, NumberStyles.Float, c, out double real) ? real : throw new FormatException();
            if (type == typeof(DateTime)) return DateTime.TryParse(value, c, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTime time) ? time : throw new FormatException();
            if (type.IsEnum)
            {
                string? name = Enum.GetNames(type).FirstOrDefault(n => JsonNamingPolicy.CamelCase.ConvertName(n) == value);
                return name == null ? throw new FormatException() : Enum.Parse(type, name);
            }
            throw new NotSupportedException("Query parameters cannot have the type " + type.Name + ".");
        }
    }
}
