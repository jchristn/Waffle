namespace Waffle.Runner.Protocol
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Text;
    using System.Text.Json;

    /// <summary>
    /// Joins the parts of large records of one run. Parts may arrive more than once and in any order. Not thread safe.
    /// </summary>
    public class RunnerRecordAssembler
    {
        private readonly int _MaxRecordBytes;
        private readonly Dictionary<string, string?[]> _Parts = new Dictionary<string, string?[]>(StringComparer.Ordinal);

        /// <summary>
        /// Records of which some parts are missing.
        /// </summary>
        public int Pending
        {
            get { return _Parts.Count; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="maxRecordBytes">Largest record after decompression. Default 256 MiB, minimum 1024.</param>
        /// <exception cref="ArgumentOutOfRangeException">The limit is below 1024.</exception>
        public RunnerRecordAssembler(int maxRecordBytes = 256 * 1024 * 1024)
        {
            _MaxRecordBytes = RunnerGuard.Range(maxRecordBytes, 1024, Int32.MaxValue, nameof(maxRecordBytes));
        }

        /// <summary>
        /// Add a record or a part of one.
        /// </summary>
        /// <param name="record">Record. Not null.</param>
        /// <returns>The whole record with its data, or null while parts are missing.</returns>
        /// <exception cref="ArgumentNullException">Record is null.</exception>
        /// <exception cref="RunnerProtocolException">Parts disagree, or the content is damaged or too large.</exception>
        public RunnerRecord? Add(RunnerRecord record)
        {
            ArgumentNullException.ThrowIfNull(record);
            record.Validate();
            if (record.Chunk == null) return record;

            string key = record.Attempt.ToString(CultureInfo.InvariantCulture) + ":" + record.Sequence.ToString(CultureInfo.InvariantCulture);
            string?[]? parts;
            if (!_Parts.TryGetValue(key, out parts)) _Parts[key] = parts = new string?[record.Chunk.Count];
            if (parts.Length != record.Chunk.Count) throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "The parts of record " + key + " have different counts.");
            parts[record.Chunk.Index] = record.Chunk.Content;
            if (parts.Any(p => p == null)) return null;

            _Parts.Remove(key);
            return new RunnerRecord
            {
                Attempt = record.Attempt,
                Sequence = record.Sequence,
                Kind = record.Kind,
                ContentDropped = record.ContentDropped,
                Data = Decode(String.Concat(parts), key)
            };
        }

        /// <summary>
        /// Split a record into parts when its data is larger than a limit.
        /// </summary>
        /// <param name="record">Record with data. Not null.</param>
        /// <param name="maxInlineBytes">Largest data sent whole, and largest part. 1024 to 1048576.</param>
        /// <returns>The record itself, or its parts.</returns>
        /// <exception cref="ArgumentNullException">Record is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The limit is out of range.</exception>
        /// <exception cref="RunnerProtocolException">The record has no data.</exception>
        public static List<RunnerRecord> Split(RunnerRecord record, int maxInlineBytes)
        {
            ArgumentNullException.ThrowIfNull(record);
            RunnerGuard.Range(maxInlineBytes, 1024, 1024 * 1024, nameof(maxInlineBytes));
            if (record.Data == null) throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "The record has no data.");
            string json = record.Data.Value.GetRawText();
            if (RunnerProtocol.SizeOf(record.Data.Value) <= maxInlineBytes) return new List<RunnerRecord> { record };
            byte[] raw = Encoding.UTF8.GetBytes(json);

            string text;
            using (MemoryStream packed = new MemoryStream())
            {
                using (GZipStream gzip = new GZipStream(packed, CompressionLevel.Fastest, true)) gzip.Write(raw, 0, raw.Length);
                text = Convert.ToBase64String(packed.GetBuffer(), 0, (int)packed.Length);
            }
            int count = (text.Length + maxInlineBytes - 1) / maxInlineBytes;
            List<RunnerRecord> ret = new List<RunnerRecord>(count);
            for (int i = 0; i < count; i++)
            {
                int start = i * maxInlineBytes;
                ret.Add(new RunnerRecord
                {
                    Attempt = record.Attempt,
                    Sequence = record.Sequence,
                    Kind = record.Kind,
                    ContentDropped = record.ContentDropped,
                    Chunk = new RunnerRecordChunk { Index = i, Count = count, Content = text.Substring(start, Math.Min(maxInlineBytes, text.Length - start)) }
                });
            }
            return ret;
        }

        private JsonElement Decode(string text, string key)
        {
            try
            {
                using (MemoryStream packed = new MemoryStream(Convert.FromBase64String(text)))
                using (GZipStream gzip = new GZipStream(packed, CompressionMode.Decompress))
                using (MemoryStream raw = new MemoryStream())
                {
                    byte[] buffer = new byte[81920];
                    int n;
                    while ((n = gzip.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        if (raw.Length + n > _MaxRecordBytes) throw new RunnerProtocolException(RunnerErrorCodes.MessageTooLarge, "Record " + key + " is larger than " + _MaxRecordBytes.ToString(CultureInfo.InvariantCulture) + " bytes.");
                        raw.Write(buffer, 0, n);
                    }
                    using (JsonDocument doc = JsonDocument.Parse(raw.ToArray())) return doc.RootElement.Clone();
                }
            }
            catch (Exception ex) when (ex is FormatException || ex is InvalidDataException || ex is JsonException)
            {
                throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "Record " + key + " is damaged: " + ex.Message, ex);
            }
        }
    }
}
