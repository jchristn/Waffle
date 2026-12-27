namespace Waffle.Benchmarks.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.Formats.Tar;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Benchmarks.Text;
    using Waffle.Scoring;

    /// <summary>
    /// IFEval: prompts with instructions that a program can verify.
    /// </summary>
    internal sealed class IfEvalTask : IBenchmarkTask
    {
        private const string _Profiles = "/langdetect/profiles/";
        private const string _Messages = "/langdetect/utils/messages.properties";
        private const string _Model = "punkt_tab/english/";
        private IfEvalChecker? _Checker = null;

        public async Task<List<BenchmarkItem>> LoadAsync(Func<string, CancellationToken, Task<byte[]>> read, int shots, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(read);
            ArgumentOutOfRangeException.ThrowIfNotEqual(shots, 0);
            byte[] prompts = await read(BenchmarkCatalog.IfEvalPrompts, token).ConfigureAwait(false);
            LanguageDetector detector = Detector(await read(BenchmarkCatalog.LangdetectArchive, token).ConfigureAwait(false));
            _Checker = new IfEvalChecker(Splitter(await read(BenchmarkCatalog.PunktArchive, token).ConfigureAwait(false)), detector);
            List<BenchmarkItem> ret = new List<BenchmarkItem>();
            foreach (string line in Encoding.UTF8.GetString(prompts).Split('\n').Where(l => l.Trim().Length > 0))
            {
                using (JsonDocument doc = JsonDocument.Parse(line))
                {
                    List<JsonElement> arguments = doc.RootElement.GetProperty("kwargs").EnumerateArray().Select(e => e.Clone()).ToList();
                    List<KeyValuePair<string, JsonElement>> instructions = doc.RootElement.GetProperty("instruction_id_list").EnumerateArray().Select((e, i) => new KeyValuePair<string, JsonElement>(e.GetString()!, arguments[i])).ToList();
                    ret.Add(new BenchmarkItem(doc.RootElement.GetProperty("key").GetRawText(), "", doc.RootElement.GetProperty("prompt").GetString()!, null, instructions));
                }
            }
            return ret;
        }

        public void Score(BenchmarkItem item, string response, BenchmarkItemResult result)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentNullException.ThrowIfNull(result);
            IfEvalChecker checker = _Checker ?? throw new InvalidOperationException("The data is not loaded.");
            result.Checks = item.Instructions.Select(i => new BenchmarkCheck { Id = i.Key, Strict = checker.Strict(i.Key, i.Value, response), Loose = checker.Loose(i.Key, i.Value, response) }).ToList();
            result.Correct = result.Checks.All(c => c.Strict);
        }

        public List<BenchmarkMetric> Metrics(IReadOnlyList<BenchmarkItemResult> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            List<BenchmarkCheck> checks = items.SelectMany(i => i.Checks ?? new List<BenchmarkCheck>()).ToList();
            List<BenchmarkMetric> ret = new List<BenchmarkMetric>
            {
                BenchmarkMetrics.Share("promptStrict", "Prompts with every instruction followed", items.Count(i => i.Checks != null && i.Checks.All(c => c.Strict)), items.Count),
                BenchmarkMetrics.Share("promptLoose", "Prompts with every instruction followed, without the first or last line or asterisks if that helps", items.Count(i => i.Checks != null && i.Checks.All(c => c.Loose)), items.Count),
                BenchmarkMetrics.Share("instructionStrict", "Instructions followed", checks.Count(c => c.Strict), checks.Count),
                BenchmarkMetrics.Share("instructionLoose", "Instructions followed, without the first or last line or asterisks if that helps", checks.Count(c => c.Loose), checks.Count)
            };
            // Meta reports this mean. The four scores share their prompts, so the interval is that of one share over the prompts.
            BenchmarkMetric mean = new BenchmarkMetric { Name = "meanOfFour", Description = "Mean of the four scores above", Total = items.Count, Accuracy = ret.Average(m => m.Accuracy) };
            ScoreInterval interval = WilsonInterval.FromProportion(mean.Accuracy, items.Count);
            mean.Low = interval.Low;
            mean.High = interval.High;
            ret.Add(mean);
            return ret;
        }

        private static LanguageDetector Detector(byte[] archive)
        {
            Dictionary<string, string> profiles = new Dictionary<string, string>(StringComparer.Ordinal);
            string messages = "";
            using (GZipStream unzipped = new GZipStream(new MemoryStream(archive), CompressionMode.Decompress))
            using (TarReader tar = new TarReader(unzipped))
            {
                TarEntry? entry;
                while ((entry = tar.GetNextEntry()) != null)
                {
                    int profile = entry.Name.IndexOf(_Profiles, StringComparison.Ordinal);
                    bool isProfile = profile >= 0 && entry.Name.Length > profile + _Profiles.Length;
                    if (entry.DataStream == null || (!isProfile && !entry.Name.EndsWith(_Messages, StringComparison.Ordinal))) continue;
                    // .NET 8 cannot go to the next entry after the stream of this one is closed.
                    using (StreamReader reader = new StreamReader(entry.DataStream, Encoding.UTF8, true, 4096, true))
                    {
                        if (isProfile) profiles[entry.Name.Substring(profile + _Profiles.Length)] = reader.ReadToEnd();
                        else messages = reader.ReadToEnd();
                    }
                }
            }
            return new LanguageDetector(profiles, messages);
        }

        private static PunktSplitter Splitter(byte[] archive)
        {
            using (ZipArchive zip = new ZipArchive(new MemoryStream(archive), ZipArchiveMode.Read))
            {
                return new PunktSplitter(Entry(zip, "abbrev_types.txt"), Entry(zip, "collocations.tab"), Entry(zip, "sent_starters.txt"), Entry(zip, "ortho_context.tab"));
            }
        }

        private static string Entry(ZipArchive zip, string name)
        {
            ZipArchiveEntry entry = zip.GetEntry(_Model + name) ?? throw new InvalidDataException("The Punkt archive has no " + _Model + name + ".");
            using (StreamReader reader = new StreamReader(entry.Open(), Encoding.UTF8)) return reader.ReadToEnd();
        }
    }
}
