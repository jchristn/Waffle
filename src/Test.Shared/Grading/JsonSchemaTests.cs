namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Graders;

    /// <summary>
    /// Graders.JsonSchema cases.
    /// </summary>
    public static class JsonSchemaTests
    {
        private const string S = "Graders-JsonSchema";
        private const string Schema = "{\"type\":\"object\",\"properties\":{\"name\":{\"type\":\"string\"},\"tier\":{\"enum\":[\"gold\",\"silver\"]},\"items\":{\"type\":\"array\",\"minItems\":1,\"items\":{\"type\":\"object\",\"properties\":{\"sku\":{\"type\":\"string\"},\"qty\":{\"type\":\"integer\"}},\"required\":[\"sku\",\"qty\"],\"additionalProperties\":false}}},\"required\":[\"name\",\"tier\",\"items\"],\"additionalProperties\":false}";
        private const string Valid = "{\"name\":\"Ada\",\"tier\":\"gold\",\"items\":[{\"sku\":\"A1\",\"qty\":2}]}";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(S, "Graders: jsonSchema", new List<TestCaseDescriptor>
            {
                GFixtures.Case(S, "Valid", "Valid JSON passes every check", async ct =>
                {
                    List<CheckResult> r = await Run(Valid, false, ct).ConfigureAwait(false);
                    foreach (CheckResult c in r) GAssert.True(c.Status == CheckStatusEnum.Passed, c.Id + " failed: " + c.Evidence);
                    GAssert.Equal(6, r.Count, "result count");
                }),
                GFixtures.Case(S, "MissingRequired", "Missing required field fails rec.required", async ct =>
                {
                    List<CheckResult> r = await Run("{\"name\":\"Ada\",\"items\":[{\"sku\":\"A1\",\"qty\":2}]}", false, ct).ConfigureAwait(false);
                    GFixtures.Expect(r, "rec.required", false);
                    GFixtures.Expect(r, "rec.types", true);
                }),
                GFixtures.Case(S, "WrongEnum", "Wrong enum fails rec.enum", async ct =>
                {
                    List<CheckResult> r = await Run(Valid.Replace("gold", "bronze"), false, ct).ConfigureAwait(false);
                    GFixtures.Expect(r, "rec.enum", false);
                    GFixtures.Expect(r, "rec.required", true);
                }),
                GFixtures.Case(S, "WrongType", "Wrong type fails rec.types", async ct =>
                {
                    List<CheckResult> r = await Run(Valid.Replace("\"qty\":2", "\"qty\":\"two\""), false, ct).ConfigureAwait(false);
                    GFixtures.Expect(r, "rec.types", false);
                }),
                GFixtures.Case(S, "ExtraProperty", "Extra property fails rec.additionalProperties", async ct =>
                {
                    List<CheckResult> r = await Run(Valid.Replace("\"name\"", "\"note\":\"x\",\"name\""), false, ct).ConfigureAwait(false);
                    GFixtures.Expect(r, "rec.additionalProperties", false);
                }),
                GFixtures.Case(S, "FenceForbidden", "Fenced JSON fails rec.parse when fences are forbidden", async ct =>
                {
                    List<CheckResult> r = await Run("```json\n" + Valid + "\n```", false, ct).ConfigureAwait(false);
                    GFixtures.Expect(r, "rec.parse", false);
                    GFixtures.Expect(r, "rec.required", false);
                }),
                GFixtures.Case(S, "FenceAllowed", "Fenced JSON passes when fences are allowed", async ct =>
                {
                    List<CheckResult> r = await Run("```json\n" + Valid + "\n```", true, ct).ConfigureAwait(false);
                    GFixtures.Expect(r, "rec.parse", true);
                }),
                GFixtures.Case(S, "Prose", "Prose before the JSON fails rec.parse", async ct =>
                {
                    List<CheckResult> r = await Run("Here you go: " + Valid, false, ct).ConfigureAwait(false);
                    GFixtures.Expect(r, "rec.parse", false);
                }),
                GFixtures.Case(S, "Bounds", "Empty array fails rec.bounds", async ct =>
                {
                    List<CheckResult> r = await Run("{\"name\":\"Ada\",\"tier\":\"gold\",\"items\":[]}", false, ct).ConfigureAwait(false);
                    GFixtures.Expect(r, "rec.bounds", false);
                })
            }, null, null);
        }

        private static Task<List<CheckResult>> Run(string response, bool allowFence, CancellationToken ct)
        {
            GraderSpec spec = GFixtures.Spec("jsonSchema", new CheckSpec { Id = "rec" });
            spec.SchemaJson = Schema;
            spec.AllowFence = allowFence;
            return new JsonSchemaGrader().GradeAsync(GFixtures.Context(spec, response), ct);
        }
    }
}
