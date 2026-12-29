namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Data.Common;
    using System.Globalization;
    using System.Text.Json;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Reads the columns of a result row in the types of the models.
    /// </summary>
    internal sealed class RowReader
    {
        internal const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'";

        private readonly DbDataReader _Reader;

        internal RowReader(DbDataReader reader)
        {
            _Reader = Require.NotNull(reader, nameof(reader));
        }

        internal string Text(int i)
        {
            return _Reader.GetString(i);
        }

        internal string? TextOrNull(int i)
        {
            return _Reader.IsDBNull(i) ? null : _Reader.GetString(i);
        }

        internal int Int(int i)
        {
            return checked((int)Long(i));
        }

        internal int? IntOrNull(int i)
        {
            return _Reader.IsDBNull(i) ? null : Int(i);
        }

        internal long Long(int i)
        {
            return Convert.ToInt64(_Reader.GetValue(i), CultureInfo.InvariantCulture);
        }

        internal long? LongOrNull(int i)
        {
            return _Reader.IsDBNull(i) ? null : Long(i);
        }

        internal double Number(int i)
        {
            return Convert.ToDouble(_Reader.GetValue(i), CultureInfo.InvariantCulture);
        }

        internal double? NumberOrNull(int i)
        {
            return _Reader.IsDBNull(i) ? null : Number(i);
        }

        internal decimal? MoneyOrNull(int i)
        {
            // The division drops the trailing zeros that PostgreSQL adds.
            return _Reader.IsDBNull(i) ? null : Convert.ToDecimal(_Reader.GetValue(i), CultureInfo.InvariantCulture) / 1.0000000000000000000000000000m;
        }

        internal bool Flag(int i)
        {
            return Convert.ToBoolean(_Reader.GetValue(i), CultureInfo.InvariantCulture);
        }

        internal bool? FlagOrNull(int i)
        {
            return _Reader.IsDBNull(i) ? null : Flag(i);
        }

        internal DateTime Time(int i)
        {
            object value = _Reader.GetValue(i);
            return value is DateTime time ? time : DateTime.ParseExact((string)value, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
        }

        internal DateTime? TimeOrNull(int i)
        {
            return _Reader.IsDBNull(i) ? null : Time(i);
        }

        internal T Enum<T>(int i) where T : struct, Enum
        {
            string text = Text(i);
            if (!System.Enum.TryParse(text, true, out T value) || !System.Enum.IsDefined(value)) throw new InvalidOperationException("The database holds an unknown " + typeof(T).Name + ": " + text);
            return value;
        }

        internal List<string> Texts(int i)
        {
            return JsonSerializer.Deserialize<List<string>>(Text(i)) ?? new List<string>();
        }

        internal List<ChangedTest> ChangedTests(int i)
        {
            return JsonSerializer.Deserialize<List<ChangedTest>>(Text(i)) ?? new List<ChangedTest>();
        }

        internal List<RunMessage> Messages(int i)
        {
            return JsonSerializer.Deserialize<List<RunMessage>>(Text(i)) ?? new List<RunMessage>();
        }

        internal List<TaskMutant> Mutants(int i)
        {
            return JsonSerializer.Deserialize<List<TaskMutant>>(Text(i)) ?? new List<TaskMutant>();
        }

        internal Dictionary<string, string> Map(int i)
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(Text(i)) ?? new Dictionary<string, string>();
        }

        internal Dictionary<string, double> Numbers(int i)
        {
            return JsonSerializer.Deserialize<Dictionary<string, double>>(Text(i)) ?? new Dictionary<string, double>();
        }

        internal JsonElement Json(int i)
        {
            using JsonDocument document = JsonDocument.Parse(Text(i));
            return document.RootElement.Clone();
        }

        internal JsonElement? JsonOrNull(int i)
        {
            return _Reader.IsDBNull(i) ? null : Json(i);
        }
    }
}
