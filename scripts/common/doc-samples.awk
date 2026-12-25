# Writes every ```csharp block of a document to a file of its own, so that a compiler can check it.
# Usage: awk -v out=<folder> -v doc=<Name> -f doc-samples.awk <document>
# A block that starts with "namespace" is a whole file. Another block becomes a method of a class that derives from
# Test.Consumer.Docs.SampleContext, or a member of that class when it starts with "public"; its using lines move to the top.
function flush_block(    i, file, whole, member, body, usings) {
    count++
    file = out "/" doc count ".cs"
    whole = lines[1] ~ /^namespace /
    member = 0
    body = ""
    usings = ""
    for (i = 1; i <= n; i++) {
        if (whole) { body = body lines[i] "\n"; continue }
        if (lines[i] ~ /^using [A-Za-z.]+;$/) { usings = usings "    " lines[i] "\n"; continue }
        if (body == "" && lines[i] ~ /^public /) member = 1
        if (body == "" && lines[i] == "") continue
        body = body lines[i] "\n"
    }
    if (whole) printf "%s", body > file
    else {
        printf "namespace Test.Consumer.Docs\n{\n" > file
        printf "    using System;\n    using System.Collections.Generic;\n    using System.Threading;\n    using System.Threading.Tasks;\n" > file
        printf "    using Waffle;\n    using Waffle.Configuration;\n    using Waffle.Execution;\n    using Waffle.Hosting;\n    using Waffle.Journaling;\n    using Waffle.Packs;\n    using Waffle.Performance;\n    using Waffle.Reporting;\n    using Waffle.Telemetry;\n    using Waffle.Workspaces;\n" > file
        printf "%s", usings > file
        printf "    internal sealed class %sSample%d : SampleContext\n    {\n", doc, count > file
        if (!member) printf "        internal async Task RunAsync(CancellationToken token)\n        {\n" > file
        printf "%s", body > file
        if (!member) printf "        }\n" > file
        printf "    }\n}\n" > file
    }
    close(file)
}
/^```csharp[ \r]*$/ { inside = 1; n = 0; next }
/^```/ { if (inside) flush_block(); inside = 0; next }
inside { sub(/\r$/, ""); lines[++n] = $0 }
END { print doc ": " count + 0 " samples" }
