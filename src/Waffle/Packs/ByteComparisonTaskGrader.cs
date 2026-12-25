namespace Waffle.Packs
{
    using System;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Workspaces;

    /// <summary>
    /// byteComparison: files must match exactly. The evidence names a lost byte order mark or changed line endings.
    /// Thread safe (stateless).
    /// </summary>
    internal static class ByteComparisonTaskGrader
    {
        internal static async Task GradeAsync(TaskPack pack, PackTask task, IWorkspace workspace, TaskResult result, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(pack);
            ArgumentNullException.ThrowIfNull(task);
            ArgumentNullException.ThrowIfNull(workspace);
            ArgumentNullException.ThrowIfNull(result);
            foreach (PackExpectedFile file in task.Grader.Files)
            {
                byte[] expected = pack.ReadFile(file.Expected);
                try
                {
                    result.Files.Add(Compare(file.Path, expected, await workspace.ReadAsync(file.Path, token).ConfigureAwait(false)));
                }
                catch (WorkspacePathException ex)
                {
                    PackFileOutcome outcome = Compare(file.Path, expected, null);
                    outcome.Reason = ex.Message;
                    result.Files.Add(outcome);
                }
            }
            int matched = result.Files.Count(f => f.Matched);
            result.Score = (double)matched / Math.Max(result.Files.Count, 1);
            result.Outcome = result.Files.Count > 0 && matched == result.Files.Count ? TaskOutcomeEnum.Passed : TaskOutcomeEnum.Failed;
            result.Summary = matched + " of " + result.Files.Count + " files match";
            result.Reason = String.Join("; ", result.Files.Where(f => !f.Matched).Select(f => f.Path + ": " + f.Reason));
        }

        internal static PackFileOutcome Compare(string path, byte[] expected, byte[]? actual)
        {
            ArgumentNullException.ThrowIfNull(path);
            ArgumentNullException.ThrowIfNull(expected);
            PackFileOutcome ret = new PackFileOutcome { Path = path, ExpectedHash = Hash(expected), ActualHash = actual == null ? null : Hash(actual) };
            if (actual == null)
            {
                ret.Reason = "the file is missing";
                return ret;
            }
            if (expected.AsSpan().SequenceEqual(actual))
            {
                ret.Matched = true;
                return ret;
            }

            byte[] wanted = PackText.HasMark(expected) ? expected.AsSpan(3).ToArray() : expected;
            byte[] got = PackText.HasMark(actual) ? actual.AsSpan(3).ToArray() : actual;
            bool sameText = wanted.AsSpan().SequenceEqual(got);
            bool sameLines = sameText || PackText.ToLf(wanted).AsSpan().SequenceEqual(PackText.ToLf(got));
            if (!sameLines)
            {
                ret.Reason = "the content differs from the expected bytes";
                if (PackText.HasMark(expected) && !PackText.HasMark(actual)) ret.Reason += ", and the byte order mark was dropped";
                return ret;
            }
            string mark = PackText.HasMark(expected) == PackText.HasMark(actual) ? "" : PackText.HasMark(expected) ? "the byte order mark was dropped" : "a byte order mark was added";
            string lines = sameText ? "" : Endings(expected) == "CRLF" && Endings(actual) == "LF" ? "CRLF line endings became LF"
                : Endings(expected) == "LF" && Endings(actual) == "CRLF" ? "LF line endings became CRLF" : "some line endings changed";
            ret.Reason = mark + (mark.Length > 0 && lines.Length > 0 ? " and " : "") + lines;
            return ret;
        }

        private static string Endings(byte[] bytes)
        {
            int lf = bytes.Count(b => b == (byte)'\n');
            int crlf = bytes.Length - PackText.ToLf(bytes).Length;
            return lf < 1 ? "none" : crlf < 1 ? "LF" : crlf == lf ? "CRLF" : "mixed";
        }

        private static string Hash(byte[] bytes)
        {
            return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        }
    }
}
