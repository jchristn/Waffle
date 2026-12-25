namespace Waffle.Server.Core.Database
{
    using System;
    using System.Globalization;
    using System.Text;
    using System.Text.Json;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// Position after the last record of a page: the order, the sort value and the id. It keeps working when that record is
    /// deleted, and it carries no rights, because every query applies the tenant again.
    /// </summary>
    internal sealed class PageToken
    {
        internal object? Value { get; }

        internal string Id { get; }

        internal PageToken(object? value, string id)
        {
            Value = value;
            Id = Require.NotBlank(id, nameof(id));
        }

        internal static string Encode(EnumerationOrderEnum order, object? value, string id)
        {
            string? text = value switch
            {
                null => null,
                DateTime time => time.ToString(RowReader.TimeFormat, CultureInfo.InvariantCulture),
                double number => number.ToString("R", CultureInfo.InvariantCulture),
                IFormattable other => other.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString()
            };
            byte[] json = JsonSerializer.SerializeToUtf8Bytes(new string?[] { order.ToString(), text, id });
            return Convert.ToBase64String(json).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        internal static PageToken Decode(string token, EnumerationOrderEnum order, SortColumn column)
        {
            try
            {
                string base64 = token.Replace('-', '+').Replace('_', '/');
                string?[]? parts = JsonSerializer.Deserialize<string?[]>(Encoding.UTF8.GetString(Convert.FromBase64String(base64.PadRight((base64.Length + 3) / 4 * 4, '='))));
                if (parts != null && parts.Length == 3 && parts[0] == order.ToString() && !String.IsNullOrEmpty(parts[2]) && (parts[1] != null || column.Nullable))
                {
                    return new PageToken(Parse(parts[1], column.Kind), parts[2]!);
                }
            }
            catch (FormatException)
            {
            }
            catch (OverflowException)
            {
            }
            catch (JsonException)
            {
            }
            throw new ServerException(ErrorCodes.InvalidContinuationToken, "The continuation token does not belong to this list.");
        }

        private static object? Parse(string? text, SortKindEnum kind)
        {
            if (text == null) return null;
            CultureInfo c = CultureInfo.InvariantCulture;
            switch (kind)
            {
                case SortKindEnum.Time: return DateTime.ParseExact(text, RowReader.TimeFormat, c, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
                case SortKindEnum.Number: return Double.Parse(text, NumberStyles.Float, c);
                case SortKindEnum.Money: return Decimal.Parse(text, NumberStyles.Float, c);
                default: return text;
            }
        }
    }
}
