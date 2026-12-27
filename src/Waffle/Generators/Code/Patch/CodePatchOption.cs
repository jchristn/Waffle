namespace Waffle.Generators.Code.Patch
{
    using System;
    using System.Collections.Generic;
    using Waffle.Generators.Code.Sketch;

    /// <summary>
    /// One proposed patch: the patched program and what it returns for the drawn inputs. Thread safe (immutable).
    /// </summary>
    public class CodePatchOption
    {
        /// <summary>
        /// What the patch does.
        /// </summary>
        public CodePatchKindEnum Kind { get; }

        /// <summary>
        /// The patched program.
        /// </summary>
        public SketchProgram Program { get; }

        /// <summary>
        /// Results by input; null where the run fails.
        /// </summary>
        public IReadOnlyList<long?> Results { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="kind">What the patch does.</param>
        /// <param name="program">Patched program. Not null.</param>
        /// <param name="results">Results. Not null.</param>
        public CodePatchOption(CodePatchKindEnum kind, SketchProgram program, IReadOnlyList<long?> results)
        {
            ArgumentNullException.ThrowIfNull(program);
            ArgumentNullException.ThrowIfNull(results);
            Kind = Guard.Defined(kind, nameof(kind));
            Program = program;
            Results = results;
        }
    }
}
