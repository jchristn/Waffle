namespace Test.Shared.Server.Docs
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Server.Support;

    /// <summary>
    /// The model that answers the example runs of the Postman collection, so that they need no provider key.
    /// </summary>
    public static class ExampleModel
    {
        /// <summary>
        /// Start it. It answers the cases of the dimension <c>ambiguity</c> with the seed of the collection.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Running model.</returns>
        public static Task<ModelHost> StartAsync(CancellationToken token)
        {
            return ModelHost.StartAsync(FlawRunner.Request(new List<string> { "ambiguity", "writing.clarity" }, 2, 1), token);
        }

        /// <summary>
        /// Serve the model until the input ends, for <c>scripts/test-postman.sh</c>. Writes the zip files for the upload
        /// requests and then the endpoint and key.
        /// </summary>
        /// <param name="folder">Folder for the zip files.</param>
        /// <param name="input">Input. Its end stops the model.</param>
        /// <param name="output">Output.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task ServeAsync(string folder, TextReader input, TextWriter output, CancellationToken token)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(folder);
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(output);
            await File.WriteAllBytesAsync(Path.Combine(folder, ApiStory.SuiteZip), SuiteZip(), token).ConfigureAwait(false);
            await File.WriteAllBytesAsync(Path.Combine(folder, ApiStory.PackZip), PackZip(), token).ConfigureAwait(false);
            using ModelHost model = await StartAsync(token).ConfigureAwait(false);
            await output.WriteLineAsync(model.Endpoint + " " + ModelHost.Key).ConfigureAwait(false);
            await output.FlushAsync(token).ConfigureAwait(false);
            while (await input.ReadLineAsync(token).ConfigureAwait(false) != null)
            {
                // Wait for the end of the input.
            }
        }

        /// <summary>A suite as a zip file.</summary>
        /// <returns>File.</returns>
        public static byte[] SuiteZip()
        {
            return Zip("mine.json", SampleWorld.SuiteDocument);
        }

        /// <summary>A pack as a zip file.</summary>
        /// <returns>File.</returns>
        public static byte[] PackZip()
        {
            return Zip("waffle-pack.json", SampleWorld.PackDocument, "t1/task.md", "Do it.");
        }

        private static byte[] Zip(params string[] files)
        {
            using MemoryStream stream = new MemoryStream();
            using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                for (int i = 0; i < files.Length; i += 2)
                {
                    using Stream entry = archive.CreateEntry(files[i]).Open();
                    entry.Write(Encoding.UTF8.GetBytes(files[i + 1]));
                }
            }
            return stream.ToArray();
        }
    }
}
