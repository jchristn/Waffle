namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Serialization.Metadata;
    using Waffle.Subjects;

    /// <summary>
    /// Field access by name, built from the source-generated JSON metadata, so that it works under native AOT. Thread safe
    /// (immutable after the static constructor).
    /// </summary>
    public static class TelemetryAccess
    {
        private static readonly Dictionary<TelemetryRecordKindEnum, List<TelemetryAccessor>> _Specific = new Dictionary<TelemetryRecordKindEnum, List<TelemetryAccessor>>();
        private static readonly Dictionary<TelemetryRecordKindEnum, List<TelemetryAccessor>> _Content = new Dictionary<TelemetryRecordKindEnum, List<TelemetryAccessor>>();
        private static readonly Dictionary<TelemetryRecordKindEnum, Dictionary<string, TelemetryAccessor>> _ByName = new Dictionary<TelemetryRecordKindEnum, Dictionary<string, TelemetryAccessor>>();
        private static readonly Dictionary<TelemetryRecordKindEnum, List<string>> _Undocumented = new Dictionary<TelemetryRecordKindEnum, List<string>>();

        static TelemetryAccess()
        {
            foreach (JsonDerivedType type in TelemetryJson.Context.TelemetryRecord.PolymorphismOptions!.DerivedTypes)
            {
                JsonTypeInfo info = TelemetryJson.Context.GetTypeInfo(type.DerivedType) ?? throw new InvalidOperationException("No JSON metadata for " + type.DerivedType.Name + ".");
                TelemetryRecordKindEnum kind = Enum.Parse<TelemetryRecordKindEnum>((string)type.TypeDiscriminator!);
                List<TelemetryAccessor> specific = new List<TelemetryAccessor>();
                Dictionary<string, TelemetryAccessor> byName = new Dictionary<string, TelemetryAccessor>(StringComparer.Ordinal);
                List<string> undocumented = new List<string>();
                foreach (JsonPropertyInfo p in info.Properties)
                {
                    if (p.Get == null || p.Set == null) continue;
                    TelemetryField? field = TelemetryCatalog.Find(kind, p.Name);
                    if (field == null)
                    {
                        undocumented.Add(p.Name);
                        continue;
                    }
                    TelemetryAccessor a = new TelemetryAccessor(field, p.PropertyType, p.Get, p.Set);
                    byName[p.Name] = a;
                    if (field.Kind != null) specific.Add(a);
                }
                _Specific[kind] = specific;
                _Content[kind] = specific.Where(a => a.Field.Sensitivity == TelemetrySensitivityEnum.Content).ToList();
                _ByName[kind] = byName;
                _Undocumented[kind] = undocumented;
            }
        }

        /// <summary>
        /// The value of a field.
        /// </summary>
        /// <param name="record">Record. Not null.</param>
        /// <param name="field">Field name, or kind.</param>
        /// <returns>Value, or null when it is missing or the record has no such field.</returns>
        /// <exception cref="ArgumentNullException">Record is null.</exception>
        public static object? Get(TelemetryRecord record, string? field)
        {
            ArgumentNullException.ThrowIfNull(record);
            if (field == "kind") return record.Kind;
            TelemetryAccessor? a;
            return field != null && _ByName[record.Kind].TryGetValue(field, out a) ? a.Get(record) : null;
        }

        /// <summary>
        /// The value of a field as text, in the invariant culture. Lists and maps are separated by semicolons.
        /// </summary>
        /// <param name="record">Record. Not null.</param>
        /// <param name="field">Field name, or kind.</param>
        /// <returns>Text, or null when the value is missing.</returns>
        /// <exception cref="ArgumentNullException">Record is null.</exception>
        public static string? GetText(TelemetryRecord record, string? field)
        {
            object? v = Get(record, field);
            if (v == null) return null;
            if (v is string s) return s;
            if (v is DateTime t) return t.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ", CultureInfo.InvariantCulture);
            if (v is bool b) return b ? "true" : "false";
            if (v is List<string> list) return String.Join("; ", list);
            if (v is Dictionary<string, string> map) return String.Join("; ", map.Select(p => p.Key + "=" + p.Value));
            if (v is Dictionary<string, double> numbers) return String.Join("; ", numbers.Select(p => p.Key + "=" + p.Value.ToString(CultureInfo.InvariantCulture)));
            if (v is Dictionary<string, TelemetryMissingEnum> missing) return String.Join("; ", missing.Select(p => p.Key + "=" + p.Value));
            if (v is Dictionary<string, TelemetryOriginEnum> origins) return String.Join("; ", origins.Select(p => p.Key + "=" + p.Value));
            if (v is Dictionary<string, TelemetryContent> content) return String.Join("; ", content.Select(p => p.Key + "=" + p.Value.Bytes.ToString(CultureInfo.InvariantCulture) + " bytes"));
            if (v is List<StreamPart> parts) return parts.Count.ToString(CultureInfo.InvariantCulture) + " parts";
            if (v is List<OutputPart> output) return output.Count.ToString(CultureInfo.InvariantCulture) + " parts";
            if (v is List<TextSpan> spans) return String.Join("; ", spans.Select(x => x.Start.ToString(CultureInfo.InvariantCulture) + "+" + x.Length.ToString(CultureInfo.InvariantCulture)));
            return v is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : v.ToString();
        }

        internal static IReadOnlyList<TelemetryAccessor> Specific(TelemetryRecordKindEnum kind)
        {
            return _Specific[kind];
        }

        internal static IReadOnlyList<TelemetryAccessor> Contents(TelemetryRecordKindEnum kind)
        {
            return _Content[kind];
        }

        /// <summary>
        /// JSON properties of a kind of record that the catalog does not describe. Always empty in a correct build.
        /// </summary>
        /// <param name="kind">Kind.</param>
        /// <returns>Names.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Unknown kind.</exception>
        public static IReadOnlyList<string> Undocumented(TelemetryRecordKindEnum kind)
        {
            return _Undocumented[Guard.Defined(kind, nameof(kind))];
        }

        /// <summary>
        /// Whether the record class of a kind has a property for a catalog field.
        /// </summary>
        /// <param name="kind">Kind.</param>
        /// <param name="field">Field name.</param>
        /// <returns>True when it has one.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Unknown kind.</exception>
        public static bool Has(TelemetryRecordKindEnum kind, string? field)
        {
            return field != null && (field == "kind" || _ByName[Guard.Defined(kind, nameof(kind))].ContainsKey(field));
        }

        /// <summary>
        /// A copy that shares nothing the caller may still change.
        /// </summary>
        internal static TelemetryRecord Copy(TelemetryRecord record)
        {
            TelemetryRecord ret = record.ShallowCopy();
            if (record.Missing != null) ret.Missing = new Dictionary<string, TelemetryMissingEnum>(record.Missing, StringComparer.Ordinal);
            if (record.Origins != null) ret.Origins = new Dictionary<string, TelemetryOriginEnum>(record.Origins, StringComparer.Ordinal);
            foreach (TelemetryAccessor a in _Specific[record.Kind])
            {
                if (a.Field.Type != TelemetryFieldTypeEnum.List && a.Field.Type != TelemetryFieldTypeEnum.Map && a.Field.Type != TelemetryFieldTypeEnum.Objects) continue;
                object? v = a.Get(ret);
                if (v is List<string> list) a.Set(ret, new List<string>(list));
                else if (v is Dictionary<string, string> map) a.Set(ret, new Dictionary<string, string>(map, map.Comparer));
                else if (v is Dictionary<string, double> numbers) a.Set(ret, new Dictionary<string, double>(numbers, numbers.Comparer));
                else if (v is List<StreamPart> parts) a.Set(ret, new List<StreamPart>(parts));
                else if (v is List<OutputPart> output) a.Set(ret, new List<OutputPart>(output));
                else if (v is List<TextSpan> spans) a.Set(ret, new List<TextSpan>(spans));
            }
            return ret;
        }

        /// <summary>
        /// Approximate size of a record's content in bytes of memory.
        /// </summary>
        internal static long ContentSize(TelemetryRecord record)
        {
            long n = 0;
            foreach (TelemetryAccessor a in _Content[record.Kind])
            {
                object? v = a.Get(record);
                if (v is string s) n += 2L * s.Length;
                else if (v is List<string> list) foreach (string item in list) n += 2L * (item?.Length ?? 0);
            }
            return n;
        }

        /// <summary>
        /// Remove the content of a record and say why.
        /// </summary>
        internal static bool RemoveContent(TelemetryRecord record, TelemetryMissingEnum reason)
        {
            bool any = false;
            foreach (TelemetryAccessor a in _Content[record.Kind])
            {
                if (a.Get(record) == null) continue;
                a.Set(record, null);
                record.SetMissing(reason, a.Field.Name);
                any = true;
            }
            return any;
        }
    }
}
