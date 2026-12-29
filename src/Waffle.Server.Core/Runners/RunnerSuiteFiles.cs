namespace Waffle.Server.Core.Runners
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Runs;
    using Waffle.Server.Core.Services;
    using Waffle.Suites;

    /// <summary>
    /// The suite files of a run as a runner gets them: in the offer, or ahead of it in parts.
    /// </summary>
    internal sealed class RunnerSuiteFiles
    {
        internal List<SuiteDocument> Files { get; }

        // Without the ability every offer stays as it always was.
        internal bool InParts { get; }

        private RunnerSuiteFiles(List<SuiteDocument> files, bool inParts)
        {
            Files = files;
            InParts = inParts;
        }

        internal static async Task<RunnerSuiteFiles> ReadAsync(IEnumerable<ISuiteSource> sources, bool takesParts, CancellationToken token)
        {
            List<SuiteDocument> files = new List<SuiteDocument>();
            foreach (ISuiteSource source in Require.NotNull(sources, nameof(sources))) files.AddRange(await source.ReadAllAsync(token).ConfigureAwait(false));
            SuiteNeeds needs = SuiteNeeds.Of(files.Select(f => f.Content));
            if (!takesParts || (!needs.Changes && !needs.Parts)) return new RunnerSuiteFiles(files, false);
            return new RunnerSuiteFiles(Named(files), true);
        }

        internal void AddTo(RunnerRunSettings settings)
        {
            Require.NotNull(settings, nameof(settings));
            if (InParts) settings.SuiteRefs = Files.ConvertAll(f => RunnerSuiteRef.For(f.Path, f.Content));
            else settings.Suites.AddRange(Files.Select(f => new RunnerSuiteFile { Name = f.Path, Content = f.Content }));
        }

        internal IEnumerable<RunnerSuitePart> Parts(string runId, long epoch)
        {
            return InParts ? Files.SelectMany(f => RunnerSuitePart.Split(runId, epoch, f.Path, f.Content)) : new List<RunnerSuitePart>();
        }

        // Files of several suites can have one name, and a runner tells them apart by name. A document may have another in the same folder.
        private static List<SuiteDocument> Named(List<SuiteDocument> files)
        {
            Dictionary<string, string> taken = new Dictionary<string, string>(StringComparer.Ordinal);
            List<SuiteDocument> ret = new List<SuiteDocument>();
            foreach (SuiteDocument file in files.Where(f => f.Content.Length > 0))
            {
                string name = file.Path;
                if (taken.TryGetValue(name, out string? same))
                {
                    if (!SuiteText.IsDocument(name))
                    {
                        if (same == file.Content) continue;
                        throw new ServerException(ErrorCodes.ValidationFailed, "Two suites of this run have a different file " + name + ", so a runner cannot get both. Rename one of them.");
                    }
                    string end = Path.GetExtension(name);
                    name = NewIds.Free(name.Substring(0, name.Length - end.Length), end, taken.ContainsKey);
                }
                taken[name] = file.Content;
                ret.Add(new SuiteDocument { Path = name, Content = file.Content, Source = file.Source });
            }
            return ret;
        }
    }
}
