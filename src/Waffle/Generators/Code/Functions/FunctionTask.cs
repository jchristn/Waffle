namespace Waffle.Generators.Code.Functions
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Nodes;

    /// <summary>
    /// A function to write: what it does, a right solution in Python, solutions with one slip each, inputs, and the
    /// result computed by code of Waffle that does not use the solution.
    /// </summary>
    internal sealed class FunctionTask
    {
        /// <summary>
        /// Name, parameters and description of the function.
        /// </summary>
        internal string Name { get; }

        internal string Parameters { get; }

        internal string Statement { get; }

        internal string Solution { get; }

        /// <summary>
        /// Texts of the solution and what a slip puts in their place, in turn.
        /// </summary>
        internal string[] Slips { get; }

        /// <summary>
        /// Arguments of a test. The number grows with the test, from 0 for the smallest input.
        /// </summary>
        internal Func<int, JsonArray> Input { get; }

        internal Func<JsonArray, JsonNode> Expected { get; }

        internal FunctionTask(string name, string parameters, string statement, string solution, string[] slips, Func<int, JsonArray> input, Func<JsonArray, JsonNode> expected)
        {
            Name = name;
            Parameters = parameters;
            Statement = statement;
            Solution = solution;
            Slips = slips;
            Input = input;
            Expected = expected;
        }

        internal List<string> Slipped()
        {
            List<string> ret = new List<string>();
            for (int i = 0; i < Slips.Length; i += 2)
            {
                if (!Solution.Contains(Slips[i], StringComparison.Ordinal)) throw new InvalidOperationException("The solution of " + Name + " has no " + Slips[i] + ".");
                ret.Add(Solution.Replace(Slips[i], Slips[i + 1], StringComparison.Ordinal));
            }
            return ret;
        }
    }
}
