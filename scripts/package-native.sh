#!/usr/bin/env bash
# Turn a native publish folder of Waffle.Cli into release files: the program alone, and an archive of the program with
# its task packs. Unpacks the archive again and runs the program from it, so it must run on the platform it was built for.
# Usage: scripts/package-native.sh <publish folder> <rid> <output folder>
set -euo pipefail
[ $# -eq 3 ] || { sed -n '2,4s/^# //p' "$0" >&2; exit 2; }
root="$(cd "$(dirname "$0")/.." && pwd)"
published="$(cd "$1" && pwd)"
rid="$2"
mkdir -p "$3"
dist="$(cd "$3" && pwd)"
ext=""
[ -f "$published/Waffle.Cli.exe" ] && ext=".exe"
[ -f "$published/Waffle.Cli$ext" ] || { echo "$published holds no Waffle.Cli." >&2; exit 1; }
[ -d "$published/packs" ] || { echo "$published holds no packs." >&2; exit 1; }

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
folder="$work/waffle-$rid"
mkdir "$folder"
cp "$published/Waffle.Cli$ext" "$folder/waffle$ext"
cp -R "$published/packs" "$folder/packs"
# The library of SQLite, which runs the queries of the code.sql tests, lies beside the program.
sqlite=""
for name in libe_sqlite3.dylib libe_sqlite3.so e_sqlite3.dll; do
  if [ -f "$published/$name" ]; then sqlite="$name"; cp "$published/$name" "$folder/$name"; fi
done
[ -n "$sqlite" ] || { echo "$published holds no library of SQLite." >&2; exit 1; }
cp "$root/README.md" "$root/LICENSE.md" "$folder/"
cp "$published/Waffle.Cli$ext" "$dist/waffle-$rid$ext"

mkdir "$work/try"
if [ -n "$ext" ]; then
  archive="$dist/waffle-$rid.zip"
  rm -f "$archive"
  (cd "$work" && 7z a -tzip -bso0 "$archive" "waffle-$rid")
  (cd "$work/try" && 7z x -bso0 "$archive")
else
  archive="$dist/waffle-$rid.tar.gz"
  tar -C "$work" -czf "$archive" "waffle-$rid"
  tar -C "$work/try" -xzf "$archive"
fi

# From another folder, so that the packs are found beside the program and nowhere else.
cd "$work/try"
diff -r "$root/packs" "waffle-$rid/packs"
"./waffle-$rid/waffle$ext" validate > "$work/validate.log" || { cat "$work/validate.log" >&2; exit 1; }
"./waffle-$rid/waffle$ext" pack list > "$work/packs.log"
for pack in "$root"/packs/*/; do
  grep -q "$(basename "$pack")" "$work/packs.log" || { echo "The program does not find the pack $(basename "$pack")." >&2; cat "$work/packs.log" >&2; exit 1; }
done
echo "Made $archive"
