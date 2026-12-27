#!/usr/bin/env bash
# Installs the packed tool eavfw in a new app, and makes a manifest with it.
#
#   scripts/try-package.sh <folder with the package> <version>
set -euo pipefail

packages=$(cd "$1" && pwd)
version=$2
app=$(mktemp -d)
trap 'rm -rf "$app"' EXIT
cd "$app"

mkdir -p src/Crm.Models
echo '<Project><PropertyGroup><CustomizationPrefix>Crm</CustomizationPrefix></PropertyGroup></Project>' > src/Crm.Models/Crm.Models.csproj
cat > src/Crm.Models/manifest.json <<'JSON'
{
  "version": "1.0.0",
  "entities": {
    "Company": {
      "pluralName": "Companies",
      "attributes": { "Name": { "isPrimaryField": true } }
    }
  }
}
JSON

fail() { echo "try-package: error: $1" >&2; exit 1; }

dotnet new tool-manifest > /dev/null
dotnet tool install eavfw --version "$version" --add-source "$packages"

[ "$(dotnet eavfw --version | tr -d '\r')" = "$version" ] || fail "the tool tells another version than $version"

dotnet eavfw generate --json > answer.json
cat answer.json
node -e '
  const answer = JSON.parse(require("fs").readFileSync("answer.json", "utf8"));
  if (!answer.ok || answer.changes[0].kind !== "add-table" || !answer.written.includes("src/Crm.Models/obj/manifest.g.json")) process.exit(1);
' || fail "generate gives another answer"
[ -f src/Crm.Models/obj/manifest.g.json ] || fail "there is no complete manifest"

dotnet eavfw lint
dotnet eavfw show Company

sed 's/"isPrimaryField": true/"type": "phone"/' src/Crm.Models/manifest.json > wrong.json
mv wrong.json src/Crm.Models/manifest.json
code=0
dotnet eavfw generate || code=$?
[ "$code" = 1 ] || fail "a mistake in the manifest gives exit code $code, not 1"
echo "try-package: eavfw $version works here."
