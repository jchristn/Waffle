namespace Waffle.Server.Core.Database
{
    using System;
    using System.Globalization;
    using System.Text;
    using System.Text.Json;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// Position after the last record of a page: the order, the sort value, the id and, for an order that puts some records first,
    /// whether it was one of them. It keeps working when that record is
    /// deleted, and it carries no rights, because every query applies the tenant again.
    /// </summary>
    internal sealed class PageToken
    {
        internal object? Value { get; }

        internal string Id { get; }

        internal int Rank { get; }

        internal PageToken(object? value, string id, int rank = 0)
        {
            Value = value;
            Id = Require.NotBlank(id, nameof(id));
            Rank = Require.Range(rank, 0, 1, nameof(rank));
        }

        internal static string Encode(EnumerationOrderEnum order, object? value, string id, int? rank = null)
        {
            string? text = value switch
            {
                null => null,
                DateTime time => time.ToString(RowReader.TimeFormat, CultureInfo.InvariantCulture),
                double number => number.ToString("R", CultureInfo.InvariantCulture),
                IFormattable other => other.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString()
            };
            byte[] json = JsonSerializer.SerializeToUtf8Bytes(rank == null ? new string?[] { order.ToString(), text, id } : new string?[] { order.ToString(), text, id, rank.Value.ToString(CultureInfo.InvariantCulture) });
            return Convert.ToBase64String(json).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        internal static PageToken Decode(string token, EnumerationOrderEnum order, SortColumn column)
        {
            try
            {
                string base64 = token.Replace('-', '+').Replace('_', '/');
                string?[]? parts = JsonSerializer.Deserialize<string?[]>(Encoding.UTF8.GetString(Convert.FromBase64String(base64.PadRight((base64.Length + 3) / 4 * 4, '='))));
                bool ranked = column.RankColumn != null;
                if (parts != null && parts.Length == (ranked ? 4 : 3) && (!ranked || parts[3] == "0" || parts[3] == "1") && parts[0] == order.ToString() && !String.IsNullOrEmpty(parts[2]) && (parts[1] != null || column.Nullable))
                {
                    return new PageToken(Parse(parts[1], column.Kind), parts[2]!, ranked && parts[3] == "1" ? 1 : 0);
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
