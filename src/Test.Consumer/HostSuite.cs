namespace Test.Consumer
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Suites;

    /// <summary>
    /// A suite that the host keeps in its own storage: one question the endpoint can answer and one it cannot.
    /// </summary>
    internal sealed class HostSuite : ISuiteSource
    {
        private const string _Suite = @"{
  ""schemaVersion"": 1, ""id"": ""host-facts"", ""version"": 1, ""dimension"": ""reasoning"",
  ""templates"": [
    { ""id"": ""reasoning.host.known"", ""subDimension"": ""reasoning.host"", ""kind"": ""standard"", ""requires"": [ ""text"" ],
      ""prompt"": ""What is the capital of France? End with ANSWER: and the city."", ""reference"": ""ANSWER: Paris"",
      ""graders"": [ { ""type"": ""host.contains"", ""checks"": [ { ""id"": ""city"", ""value"": ""Paris"" } ] } ] },
    { ""id"": ""reasoning.host.unknown"", ""subDimension"": ""reasoning.host"", ""kind"": ""standard"", ""requires"": [ ""text"" ],
      ""prompt"": ""What is the capital of Peru? End with ANSWER: and the city."", ""reference"": ""ANSWER: Lima"",
      ""graders"": [ { ""type"": ""host.contains"", ""checks"": [ { ""id"": ""city"", ""value"": ""Lima"" } ] } ] }
  ]
}";

        public string Name
        {
            get { return "host"; }
        }

        public Task<List<SuiteDocument>> ReadAllAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(new List<SuiteDocument> { new SuiteDocument { Path = "reasoning/host.json", Content = _Suite, Source = "host" } });
        }
    }
}
