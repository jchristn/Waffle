#!/usr/bin/env bash
# Pack the library and the tool, look inside the packages, then install the tool into a temporary folder and use it from
# outside the repository, on net8.0 and net10.0. The globally installed tool, the NuGet cache and the settings of the
# person who runs this stay as they are.
# Usage: scripts/test-packages.sh [output folder]     keeps the packages there. The default is a temporary folder.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
[ $# -le 1 ] || { sed -n '2,5s/^# //p' "$0" >&2; exit 2; }
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
out="$work/out"
if [ $# -eq 1 ]; then mkdir -p "$1"; out="$(cd "$1" && pwd)"; fi
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$root/src/Directory.Build.props")"
fail() { echo "FAILED: $*" >&2; exit 1; }

dotnet pack "$root/src/Waffle/Waffle.csproj" -c Release -o "$out" -nologo -v quiet
dotnet pack "$root/src/Waffle.Cli/Waffle.Cli.csproj" -c Release -o "$out" -nologo -v quiet
for file in "Waffle.Eval.$version.nupkg" "Waffle.Eval.$version.snupkg" "Waffle.Eval.Cli.$version.nupkg"; do
  [ -f "$out/$file" ] || fail "$file was not made."
  mkdir "$work/$file"
  unzip -q "$out/$file" -d "$work/$file"
done
library="$work/Waffle.Eval.$version.nupkg"
symbols="$work/Waffle.Eval.$version.snupkg"
tool="$work/Waffle.Eval.Cli.$version.nupkg"

for package in "$library" "$tool"; do
  cmp "$root/README.md" "$package/README.md"
  cmp "$root/THIRD_PARTY_NOTICES.md" "$package/THIRD_PARTY_NOTICES.md"
  cmp "$root/assets/logo-nuget.png" "$package/logo-nuget.png"
  for text in '<license type="expression">MIT</license>' '<icon>logo-nuget.png</icon>' '<readme>README.md</readme>' "<version>$version</version>"; do
    grep -qF "$text" "$package"/*.nuspec || fail "$(basename "$package") does not say $text."
  done
done
[ "$(grep -o '<dependency id="[^"]*"' "$library"/*.nuspec | sort -u)" = '<dependency id="PrettyId"
<dependency id="SQLitePCLRaw.bundle_e_sqlite3"' ] || fail "the library may depend on PrettyId and SQLite only."
for tfm in net8.0 net10.0; do
  [ -f "$library/lib/$tfm/Waffle.dll" ] && [ -f "$library/lib/$tfm/Waffle.xml" ] && [ -f "$symbols/lib/$tfm/Waffle.pdb" ] || fail "$tfm lacks the library, its documentation or its symbols."
  # Exactly the packs that are in git: nothing that a build or a run left in the folder.
  (cd "$root" && git ls-files packs | sort) > "$work/expected"
  (cd "$tool/tools/$tfm/any" && find packs -type f | sort) > "$work/found"
  diff "$work/expected" "$work/found" || fail "the packs in the tool differ from those in git."
  diff -r "$root/packs" "$tool/tools/$tfm/any/packs"
done

# Everything else must be of a known kind, so that a report, a key or a settings file cannot slip in.
strange="$(cd "$work" && find "$(basename "$library")" "$(basename "$symbols")" "$(basename "$tool")" -type f ! -path '*/any/packs/*' \
  ! -path '*/any/runtimes/*/native/libe_sqlite3.so' ! -path '*/any/runtimes/*/native/libe_sqlite3.dylib' \
  ! -name '*.dll' ! -name '*.pdb' ! -name 'Waffle*.xml' ! -name '*.nuspec' ! -name '.rels' ! -name '*.psmdcp' ! -name '[[]Content_Types[]].xml' \
  ! -name README.md ! -name THIRD_PARTY_NOTICES.md ! -name logo-nuget.png ! -name DotnetToolSettings.xml ! -name Waffle.Cli.deps.json ! -name Waffle.Cli.runtimeconfig.json)"
[ -z "$strange" ] || fail "unexpected files: $strange"
systems="$(cd "$tool/tools/net10.0/any/runtimes" && printf '%s ' */native/*e_sqlite3.*)"
for rid in win-x64 win-arm64 osx-x64 osx-arm64 linux-x64 linux-arm64 linux-musl-x64; do
  case " $systems" in *" $rid/native/"*) ;; *) fail "the tool has no SQLite for $rid: $systems" ;; esac
done
# Neither the folder of the checkout nor the home folder may be named in our own files.
for private in "$root" "$HOME"; do
  if found="$(grep -rlaF -- "$private" "$library" "$symbols" "$tool" | grep '/Waffle[^/]*$')"; then fail "files name $private: $found"; fi
done

cat > "$work/nuget.config" <<CONFIG
<configuration><packageSources><clear /><add key="local" value="$out" /></packageSources></configuration>
CONFIG
export NUGET_PACKAGES="$work/cache" WAFFLE_CONFIG_DIR="$work/config" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
mkdir "$work/elsewhere"
cd "$work/elsewhere"
for tfm in net8.0 net10.0; do
  dotnet tool install Waffle.Eval.Cli --tool-path "$work/tools with space/$tfm" --version "$version" --framework "$tfm" --configfile "$work/nuget.config"
  waffle="$work/tools with space/$tfm/waffle"
  [ -x "$waffle" ] || waffle="$waffle.exe"
  "$waffle" --version | tee "$work/version"
  grep -qF "waffle $version" "$work/version" || fail "the tool is not version $version."
  "$waffle" validate > "$work/validate.log" || { cat "$work/validate.log" >&2; fail "validate"; }
  tail -n 1 "$work/validate.log"
  "$waffle" pack list > "$work/packs.log"
  for pack in "$root"/packs/*/; do
    grep -qw "$(basename "$pack")" "$work/packs.log" || { cat "$work/packs.log" >&2; fail "the tool does not find the pack $(basename "$pack")."; }
  done
done
[ -z "$(ls -A "$work/elsewhere")" ] || fail "the tool left files in the current folder."
echo "The packages of version $version are complete and the tool runs."
