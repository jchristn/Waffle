namespace Waffle.Server.Core.Catalog
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.Json.Nodes;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Models;
    using Waffle.Suites;

    /// <summary>
    /// Makes the sets of suite files that runs keep.
    /// </summary>
    internal static class TestSets
    {
        /// <summary>
        /// Name of the source that holds the changes of the tests that ship with Waffle, as reports show it.
        /// </summary>
        internal const string ChangesName = "changes";

        internal static TestSet Create(string tenantId, string name, Dictionary<string, string> files)
        {
            Require.NotBlank(tenantId, nameof(tenantId));
            Require.NotBlank(name, nameof(name));
            Require.NotNull(files, nameof(files));
            JsonArray all = new JsonArray(name);
            foreach (KeyValuePair<string, string> file in files.OrderBy(f => f.Key, StringComparer.Ordinal))
            {
                all.Add(file.Key);
                all.Add(file.Value);
            }
            return new TestSet { TenantId = tenantId, Name = name, Files = files, Hash = FileSet.HashOf(Encoding.UTF8.GetBytes(all.ToJsonString())) };
        }

        internal static Dictionary<string, string> Files(IEnumerable<StoredTestChange> changes)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
            // A document has one version of its suite, and changes can come from different ones.
            foreach (IGrouping<string, StoredTestChange> document in Require.NotNull(changes, nameof(changes)).GroupBy(c => c.Suite + "\n" + c.BaseVersion.ToString(CultureInfo.InvariantCulture), StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                StoredTestChange first = document.First();
                string version = Math.Max(first.BaseVersion, 1).ToString(CultureInfo.InvariantCulture);
                StringBuilder text = new StringBuilder("{\n  \"changes\": 1,\n  \"suite\": ").Append(JsonValue.Create(first.Suite)!.ToJsonString()).Append(",\n  \"baseVersion\": ").Append(version).Append(",\n  \"templates\": [\n");
                text.Append(String.Join(",\n", document.OrderBy(c => c.TestId, StringComparer.Ordinal).Select(c => c.Template ?? throw new InvalidOperationException("The change of " + c.TestId + " was read without its text."))));
                ret["changes/" + first.Suite + "-" + version + ".json"] = text.Append("\n  ]\n}\n").ToString();
            }
            return ret;
        }

        internal static List<ISuiteSource> Sources(IEnumerable<TestSet> sets)
        {
            return Require.NotNull(sets, nameof(sets)).Select(s => (ISuiteSource)new StoredSuiteSource(s.Name, s.Files)).ToList();
        }
    }
}
