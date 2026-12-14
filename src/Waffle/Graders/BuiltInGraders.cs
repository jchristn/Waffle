namespace Waffle.Graders
{
    using System;

    /// <summary>
    /// Registers the eleven built-in graders. Thread safe (stateless).
    /// </summary>
    public static class BuiltInGraders
    {
        /// <summary>
        /// Register jsonSchema, constraints, exactAnswer, numeric, checker, diff, seededSet, transcript,
        /// consistency, calibration and rubric.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        /// <exception cref="ArgumentNullException">Registry is null.</exception>
        public static void RegisterAll(GraderRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new JsonSchemaGrader());
            registry.Register(new ConstraintsGrader());
            registry.Register(new ExactAnswerGrader());
            registry.Register(new NumericGrader());
            registry.Register(new CheckerGrader());
            registry.Register(new DiffGrader());
            registry.Register(new SeededSetGrader());
            registry.Register(new TranscriptGrader());
            registry.Register(new ConsistencyGrader());
            registry.Register(new CalibrationGrader());
            registry.Register(new RubricGrader());
        }
    }
}
