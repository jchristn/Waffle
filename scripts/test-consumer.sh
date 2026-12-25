#!/usr/bin/env bash
# Pack Waffle.Eval (which validates its API against 0.1.0), then build and run Test.Consumer against that package.
set -euo pipefail
cd "$(dirname "$0")/.."
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
base="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/Directory.Build.props)"
# A new version each time, so that NuGet never serves an older build from its cache.
version="$base-local.$(date +%s)"
dotnet pack src/Waffle/Waffle.csproj -c Release -o "$work/feed" -p:Version="$version" -nologo -v quiet
cat > "$work/nuget.config" <<CONFIG
<configuration>
  <packageSources><clear /><add key="local" value="$work/feed" /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="Waffle.Eval" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
CONFIG
dotnet build src/Test.Consumer -nologo -v quiet -p:WaffleEvalVersion="$version" -p:RestoreConfigFile="$work/nuget.config" -p:RestorePackagesPath="$work/packages"
for tfm in net8.0 net10.0; do
  "src/Test.Consumer/bin/Debug/$tfm/Test.Consumer"
done
