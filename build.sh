#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
name=PersonalityQuirks-Meitou
dotnet build checks/Checks.csproj -c Release
dotnet checks/bin/Release/net11.0/Checks.dll
mkdir -p "artifacts/$name"
for file in "$name.dll" "$name.mod" meitou.json; do
    install -m 644 "bin/Release/net11.0/$file" "artifacts/$name/$file"
done
cd artifacts
sha256sum "$name/$name.dll" "$name/$name.mod" "$name/meitou.json" > checksums
# Package only runtime files, even if the staging directory has old builds or local files.
python3 - "$name" <<'PYTHON'
import sys, zipfile
name = sys.argv[1]
with zipfile.ZipFile(name + ".zip", "w", zipfile.ZIP_DEFLATED) as archive:
    for filename in (name + ".dll", name + ".mod", "meitou.json"):
        archive.write(name + "/" + filename)
PYTHON
python3 -m zipfile -t "$name.zip"
