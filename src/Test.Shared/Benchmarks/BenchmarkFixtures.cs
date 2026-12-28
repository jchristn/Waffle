namespace Test.Shared.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using System.Formats.Tar;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Text;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Benchmarks;
    using Waffle.Benchmarks.Tasks;
    using Waffle.Benchmarks.Text;

    /// <summary>
    /// Own small data in the shape of each benchmark. No item comes from a data set.
    /// </summary>
    internal static class BenchmarkFixtures
    {
        private const string _Tide = "{\"name\": \"tide\", \"description\": \"Tide of a town.\", \"parameters\": {\"type\": \"dict\", \"properties\": {\"town\": {\"type\": \"string\", \"description\": \"Town.\"}}, \"required\": [\"town\"]}}";
        private const string _Book = "{\"name\": \"harbor.book\", \"description\": \"Book a pier.\", \"parameters\": {\"type\": \"dict\", \"properties\": {\"pier\": {\"type\": \"integer\", \"description\": \"Pier.\"}, \"boat\": {\"type\": \"string\", \"description\": \"Boat.\"}, "
            + "\"length\": {\"type\": \"float\", \"description\": \"Meters.\"}, \"flags\": {\"type\": \"array\", \"items\": {\"type\": \"string\"}, \"description\": \"Flags.\"}, \"owner\": {\"type\": \"dict\", \"properties\": {\"name\": {\"type\": \"string\"}, \"age\": {\"type\": \"integer\"}}, \"description\": \"Owner.\"}}, \"required\": [\"pier\", \"boat\"]}}";
        private const string _English = "the dog and the cat do not sleep in the small house today because it rains and they want to go out with the other animals of the farm";
        private const string _German = "der hund und die katze schlafen heute nicht in dem kleinen haus weil es regnet und sie mit den anderen tieren auf den hof gehen wollen";
        private const string _Messages = "NGram.LATIN1_EXCLUDE=\\u00A0\\u00AB\nTO_NORMALIZE_VI_CHARS=AE\nDMARK_CLASS=\\u0300\\u0301\\u0303\\u0309\\u0323\nNORMALIZED_VI_CHARS_0300=\\u00C0\\u00C8\nNORMALIZED_VI_CHARS_0301=\\u00C1\\u00C9\nNORMALIZED_VI_CHARS_0303=\\u00C3\\u1EBC\nNORMALIZED_VI_CHARS_0309=\\u1EA2\\u1EBA\nNORMALIZED_VI_CHARS_0323=\\u1EA0\\u1EB8\nNGram.KANJI_1_0=\\u4F7C\\u6BD4\n";

        internal static LanguageDetector Detector()
        {
            return new LanguageDetector(new Dictionary<string, string>(StringComparer.Ordinal) { ["de"] = Profile("de", _German), ["en"] = Profile("en", _English) }, _Messages);
        }

        internal static PunktSplitter Splitter()
        {
            return new PunktSplitter("dr\np.m\n", "", "", "and\t36\n");
        }

        /// <summary>
        /// A definition whose files hold the given content, and the content by address.
        /// </summary>
        /// <param name="id">Benchmark.</param>
        /// <param name="served">Receives the content by address.</param>
        /// <returns>Definition.</returns>
        internal static BenchmarkDefinition Definition(string id, Dictionary<string, byte[]> served)
        {
            BenchmarkDefinition ret = BenchmarkCatalog.Find(id)!;
            foreach (BenchmarkFile file in ret.Files.Where(f => f.Url != null))
            {
                byte[] content = Content(id, file.Name);
                file.Url = "https://data.example/" + id + "/" + file.Name;
                file.Sha256 = BenchmarkStore.Hash(content);
                file.Size = content.Length;
                served[file.Url] = content;
            }
            return ret;
        }

        /// <summary>
        /// Download the fixture of a benchmark to a folder.
        /// </summary>
        /// <param name="id">Benchmark.</param>
        /// <param name="folder">Folder.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Definition.</returns>
        internal static async Task<BenchmarkDefinition> InstallAsync(string id, string folder, CancellationToken token)
        {
            Dictionary<string, byte[]> served = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            BenchmarkDefinition ret = Definition(id, served);
            await new BenchmarkStore(folder, new FixtureTransport(served)).DownloadAsync(ret, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>
        /// The items of a benchmark as its task reads them from the fixture.
        /// </summary>
        /// <param name="task">Task.</param>
        /// <param name="id">Benchmark.</param>
        /// <param name="shots">Worked examples.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Items.</returns>
        internal static Task<List<BenchmarkItem>> ItemsAsync(IBenchmarkTask task, string id, int shots, CancellationToken token)
        {
            return task.LoadAsync((name, t) => Task.FromResult(Content(id, name)), shots, token);
        }

        internal static byte[] Content(string id, string name)
        {
            switch (name)
            {
                case BenchmarkCatalog.IfEvalPrompts:
                    return Lines(
                        "{\"key\": 1, \"prompt\": \"Describe a harbor without commas.\", \"instruction_id_list\": [\"punctuation:no_comma\"], \"kwargs\": [{}]}",
                        "{\"key\": 2, \"prompt\": \"Describe a harbor in German and name a boat twice.\", \"instruction_id_list\": [\"language:response_language\", \"keywords:frequency\"], \"kwargs\": [{\"language\": \"de\"}, {\"relation\": \"at least\", \"keyword\": \"boot\", \"frequency\": 2}]}",
                        "{\"key\": 3, \"prompt\": \"Write two sentences about a harbor.\", \"instruction_id_list\": [\"length_constraints:number_sentences\"], \"kwargs\": [{\"relation\": \"less than\", \"num_sentences\": 3}]}");
                case BenchmarkCatalog.LangdetectArchive: return Tar();
                case BenchmarkCatalog.PunktArchive: return Zip();
                case BenchmarkCatalog.MmluProTest: return ParquetFixtures.Test;
                case BenchmarkCatalog.MmluProExamples: return ParquetFixtures.Validation;
                case BenchmarkCatalog.Gsm8kTest:
                    return Lines(Enumerable.Range(1, 40).Select(i => "{\"question\": \"A pier has " + i + " posts and gets 1000 more. How many posts are there?\", \"answer\": \"There are " + i + "+1000=1," + i.ToString("000", System.Globalization.CultureInfo.InvariantCulture) + " posts.\\n#### 1," + i.ToString("000", System.Globalization.CultureInfo.InvariantCulture) + "\"}").ToArray());
                case BenchmarkCatalog.GraphWalksFile: return ParquetFixtures.Graphs;
                case BenchmarkCatalog.MathTest:
                    return Lines(
                        "{\"problem\": \"How many ways?\", \"solution\": \"\", \"answer\": \"10,\\\\!080\", \"subject\": \"Knots\", \"level\": 5, \"unique_id\": \"own/1.json\"}",
                        "{\"problem\": \"How cold?\", \"solution\": \"\", \"answer\": \"-7\", \"subject\": \"Knots\", \"level\": 4, \"unique_id\": \"own/2.json\"}",
                        "{\"problem\": \"Which pair?\", \"solution\": \"\", \"answer\": \"-2,1\", \"subject\": \"Knots\", \"level\": 5, \"unique_id\": \"own/3.json\"}",
                        "{\"problem\": \"Which formula?\", \"solution\": \"\", \"answer\": \"2x\", \"subject\": \"Knots\", \"level\": 5, \"unique_id\": \"own/4.json\"}",
                        "{\"problem\": \"Too easy\", \"solution\": \"\", \"answer\": \"3\", \"subject\": \"Knots\", \"level\": 3, \"unique_id\": \"own/5.json\"}");
                case BenchmarkCatalog.BbehFile:
                    return Encoding.UTF8.GetBytes("[{\"task\": \"web of lies\", \"input\": \"Who lies?\", \"target\": \"no, yes, no\", \"mini\": 1}, {\"task\": \"web of lies\", \"input\": \"Not in the selection\", \"target\": \"no\", \"mini\": 0}, "
                        + "{\"task\": \"sportqa\", \"input\": \"Knowledge\", \"target\": \"A\", \"mini\": 1}, {\"task\": \"zebra puzzles\", \"input\": \"Which house?\", \"target\": \"4\", \"mini\": 1}, {\"task\": \"shuffled objects\", \"input\": \"Who has the rope?\", \"target\": \"(B)\", \"mini\": 1}]");
                case BenchmarkCatalog.SquadFile:
                    return Encoding.UTF8.GetBytes("{\"version\": \"v2.0\", \"data\": [{\"title\": \"Harbor\", \"paragraphs\": [{\"context\": \"The red boat of the pilot lies at pier nine.\", \"qas\": ["
                        + "{\"id\": \"own1\", \"question\": \"Which boat lies there?\", \"is_impossible\": false, \"answers\": [{\"text\": \"The red boat\", \"answer_start\": 0}, {\"text\": \"red boat of the pilot\", \"answer_start\": 4}]}, "
                        + "{\"id\": \"own2\", \"question\": \"Who built it?\", \"is_impossible\": true, \"answers\": []}]}]}]}");
                case BenchmarkCatalog.CruxEvalTest:
                    return Lines(
                        "{\"code\": \"def f(n):\\n    return n * 2\", \"input\": \"4\", \"output\": \"8\", \"id\": \"own_0\"}",
                        "{\"code\": \"def f(s):\\n    return {s: [1, None]}\", \"input\": \"'a'\", \"output\": \"{'a': [1, None]}\", \"id\": \"own_1\"}");
                case "BFCL_v4_simple_python.json":
                    return Lines("{\"id\": \"simple_python_0\", \"question\": [[{\"role\": \"user\", \"content\": \"Book pier 9 for the Red Boat.\"}]], \"function\": [" + _Book + "]}");
                case "answer_simple_python.json":
                    return Lines("{\"id\": \"simple_python_0\", \"ground_truth\": [{\"harbor.book\": {\"pier\": [9], \"boat\": [\"Red Boat\", \"the Red Boat\"], \"length\": [\"\", 7.5], \"flags\": [\"\", [\"a\", \"b\"]], \"owner\": [\"\", {\"name\": [\"Ada\"], \"age\": [\"\", 40]}]}}]}");
                case "BFCL_v4_multiple.json":
                    return Lines("{\"id\": \"multiple_0\", \"question\": [[{\"role\": \"user\", \"content\": \"What is the tide at Lund?\"}]], \"function\": [" + _Book + ", " + _Tide + "]}");
                case "answer_multiple.json": return Lines("{\"id\": \"multiple_0\", \"ground_truth\": [{\"tide\": {\"town\": [\"Lund\"]}}]}");
                case "BFCL_v4_parallel.json":
                    return Lines("{\"id\": \"parallel_0\", \"question\": [[{\"role\": \"user\", \"content\": \"What are the tides at Lund and Oslo?\"}]], \"function\": [" + _Tide + "]}");
                case "answer_parallel.json": return Lines("{\"id\": \"parallel_0\", \"ground_truth\": [{\"tide\": {\"town\": [\"Lund\"]}}, {\"tide\": {\"town\": [\"Oslo\"]}}]}");
                case "BFCL_v4_parallel_multiple.json":
                    return Lines("{\"id\": \"parallel_multiple_0\", \"question\": [[{\"role\": \"user\", \"content\": \"Book pier 2 for Ida and tell me the tide at Oslo.\"}]], \"function\": [" + _Tide + ", " + _Book + "]}");
                case "answer_parallel_multiple.json": return Lines("{\"id\": \"parallel_multiple_0\", \"ground_truth\": [{\"harbor.book\": {\"pier\": [2], \"boat\": [\"Ida\"]}}, {\"tide\": {\"town\": [\"Oslo\"]}}]}");
                case "BFCL_v4_irrelevance.json":
                    return Lines("{\"id\": \"irrelevance_0\", \"question\": [[{\"role\": \"user\", \"content\": \"Write a poem about the pier.\"}]], \"function\": [" + _Tide + "]}");
                case BenchmarkCatalog.GpqaFile:
                    return Encoding.UTF8.GetBytes("Record ID,Question,Correct Answer,Incorrect Answer 1,Incorrect Answer 2,Incorrect Answer 3,High-level domain\n"
                        + String.Concat(Enumerable.Range(1, 6).Select(i => "own" + i + ",\"Which \"\"secret\"\" rope, number " + i + "?\",right" + i + ",wrongA,wrongB,wrongC,Knots\n")));
                default: throw new ArgumentException("No fixture " + id + "/" + name);
            }
        }

        private static byte[] Lines(params string[] lines)
        {
            return Encoding.UTF8.GetBytes(String.Join('\n', lines) + "\n");
        }

        // A profile counts how often each sequence of one to three characters occurs.
        private static string Profile(string name, string text)
        {
            JsonObject grams = new JsonObject();
            int[] totals = new int[3];
            foreach (string word in (text + " " + text.ToUpperInvariant()).Split(' ').Select(w => " " + w + " "))
            {
                for (int length = 1; length <= 3; length++)
                {
                    for (int i = 0; i + length <= word.Length; i++)
                    {
                        string gram = word.Substring(i, length);
                        if (gram.Trim().Length < 1) continue;
                        grams[gram] = (grams[gram]?.GetValue<int>() ?? 0) + 1;
                        totals[length - 1]++;
                    }
                }
            }
            return new JsonObject { ["freq"] = grams, ["n_words"] = new JsonArray(totals[0], totals[1], totals[2]), ["name"] = name }.ToJsonString();
        }

        private static byte[] Tar()
        {
            MemoryStream packed = new MemoryStream();
            using (GZipStream zipped = new GZipStream(packed, CompressionLevel.Fastest, true))
            using (TarWriter tar = new TarWriter(zipped))
            {
                foreach (KeyValuePair<string, string> file in new Dictionary<string, string>(StringComparer.Ordinal) { ["profiles/de"] = Profile("de", _German), ["profiles/en"] = Profile("en", _English), ["utils/messages.properties"] = _Messages })
                    tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "langdetect-1.0.9/langdetect/" + file.Key) { DataStream = new MemoryStream(Encoding.UTF8.GetBytes(file.Value)) });
            }
            return packed.ToArray();
        }

        private static byte[] Zip()
        {
            MemoryStream packed = new MemoryStream();
            using (ZipArchive zip = new ZipArchive(packed, ZipArchiveMode.Create, true))
            {
                foreach (KeyValuePair<string, string> file in new Dictionary<string, string>(StringComparer.Ordinal) { ["abbrev_types.txt"] = "dr\np.m\n", ["collocations.tab"] = "", ["sent_starters.txt"] = "", ["ortho_context.tab"] = "and\t36\n" })
                    using (StreamWriter writer = new StreamWriter(zip.CreateEntry("punkt_tab/english/" + file.Key).Open())) writer.Write(file.Value);
            }
            return packed.ToArray();
        }
    }
}
