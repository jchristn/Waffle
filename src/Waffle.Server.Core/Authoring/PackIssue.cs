namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Packs;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// A problem of a pack with the part it belongs to, so that problems before and after a change can be compared.
    /// </summary>
    internal sealed class PackIssue
    {
        /// <summary>
        /// First part of <c>field</c> for the values of a pack.
        /// </summary>
        internal const string PackField = "pack";

        /// <summary>
        /// First part of <c>field</c> for a task.
        /// </summary>
        internal const string TaskField = "task";

        /// <summary>
        /// <c>field</c> for a file.
        /// </summary>
        internal const string FileField = "files";

        private static readonly Regex _Task = new Regex(@"^\$\.tasks\[(\d+)\]", RegexOptions.CultureInvariant);

        /// <summary>
        /// Place of the task in the pack, or null.
        /// </summary>
        internal int? Task { get; }

        /// <summary>
        /// Code.
        /// </summary>
        internal string Code { get; }

        /// <summary>
        /// The problem with the place in a request.
        /// </summary>
        internal FieldError Error { get; }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="problem">Problem that the library found.</param>
        internal PackIssue(PackProblem problem)
        {
            Require.NotNull(problem, nameof(problem));
            Match task = _Task.Match(problem.Path);
            Code = problem.Code;
            Error = new FieldError { Code = problem.Code, Message = problem.ToString() };
            foreach (string name in problem.Parameters.Keys) Error.Parameters[name] = problem.Parameters[name];
            if (task.Success)
            {
                Task = Int32.Parse(task.Groups[1].Value, CultureInfo.InvariantCulture);
                Error.Field = TaskField + Form(problem.Path.Substring(task.Length));
            }
            else if (problem.Path.StartsWith('$')) Error.Field = PackField + problem.Path.Substring(1);
            else
            {
                Error.Field = FileField;
                Error.Parameters["path"] = problem.Path;
            }
        }

        /// <summary>
        /// What makes the problem the same one before and after a change.
        /// </summary>
        /// <param name="content">Pack it was found in.</param>
        /// <returns>Text to compare.</returns>
        internal string Key(PackContent content)
        {
            Require.NotNull(content, nameof(content));
            string owner = Task == null ? "" : content.TaskId(Task.Value) ?? "#" + Task.Value.ToString(CultureInfo.InvariantCulture);
            return owner + "\n" + Error.Field + "\n" + Code + "\n" + String.Join("\n", Error.Parameters.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Value));
        }

        // The form of an answer is one text in a request.
        private static string Form(string path)
        {
            const string form = ".grader.outputSchema";
            return path == form || path.StartsWith(form + ".", StringComparison.Ordinal) ? form + "Json" : path;
        }
    }
}
