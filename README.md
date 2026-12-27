# The tools for the manifest of EAVFW

This repository has two tools that make the same complete manifest:

- [`eavfw`](src/EAVFW.Cli/README.md) is for you and your coding agent: `dotnet eavfw generate`, `lint`, `show`, `new-version`.
- `eavfw-manifest`, below, is for the build and for scripts. It also writes the SQL script for a database.

They are released together with the same version. Use the same version of both in an app.

## EAVFW.Extensions.Manifest.ManifestEnricherTool
A DotNET CLI tool for expanding and enriching manifest.json

### Install the tool locally

1. Build the project in **Release**
2. `dotnet tool install --add-source .\src\EAVFW.Extensions.Manifest.ManifestEnricherTool\nupkg EAVFW.Extensions.Manifest.ManifestEnricherTool`
3. Activate the tool `dotnet eavfw-manifest`

#### Update tool

1. `dotnet pack -c Release -p:PackageVersion=<higher-version>`
2. Update `.config/dotnet-tools.json`
3. `dotnet tool restore`

The new version can be used.

_Read more at [https://docs.microsoft.com/en-us/dotnet/core/tools/global-tools](https://docs.microsoft.com/en-us/dotnet/core/tools/global-tools)_.

## Install the tool globally

### Install the tool from NuGet

The latest version on NuGet can be installed globally by:
```sh
$ dotnet tool install --global EAVFW.Extensions.Manifest.ManifestEnricherTool
```
_Instructions to install a specific version can be found on [NuGet](https://www.nuget.org/packages/EAVFW.Extensions.Manifest.ManifestEnricherTool)._

Invoke the tool globally by:
```
$ eavfw-manifest
```
_This is contradictory to invoking the tool installed locally by `$ dotnet eavfw-manifest`._

#### Update tool

The tool can be updated globally by:
```
$ dotnet tool update --global EAVFW.Extensions.Manifest.ManifestEnricherTool
```

#### Uninstall tool

The tool can be uninstalled globally by:
```
$ dotnet tool uninstall --global EAVFW.Extensions.Manifest.ManifestEnricherTool
```

## Look for mistakes in a manifest

```sh
eavfw-manifest lint src/MyApp.Models
```

`lint` reads the manifest you write, its parts, and the versions in `manifests/`. It needs no database and changes nothing. It tells
all mistakes at once, each with its place and what to write instead:

```
src/MyApp.Models/manifest.json:12:18 error unknown-attribute-type entities/Order/attributes/Phone: there is no type 'phone', so the tables cannot be made.
  Fix: Write "type": { "type": "string", "format": "phone" }. ...
```

- An error means that the manifest, the tables or the C# code cannot be made, or that the app fails or loses values. A warning means
  that the app runs, but something in it does not do what is written.
- It returns 1 when there is an error. With `--strict` it does so for warnings too.
- A manifest in several files is read as one, also when you give it the folder or one of the parts.
- For an extension, give it the folder with `manifest.extensions.json`. What the app must have, such as a base entity or a variable,
  is then not asked for.
- `--explain <code>` tells more about a rule and shows an example. `--explain all` lists the rules.
- `--format json` is for other programs. `--format github` puts notes at the lines of a pull request.
- `--since origin/main` compares the files in `manifests/` with that commit, to see whether a kept version was changed. Without it
  they are compared with `HEAD`.

Make the complete manifest as well, as the app runs on that one. After a change to a manifest: make it, run `lint --strict`, and follow
each `Fix:` until it says `Nothing is wrong.`

### Turn a rule off

Write it in `eavfw-lint.json` beside the manifest, with a reason. Without a reason the rule stays on.

```json
{
  "off": [
    { "rule": "type-without-ui", "where": "entities/Meter/*", "reason": "Only a machine writes these." }
  ],
  "extraKeys": ["graphId"],
  "names": {
    "controls": ["ColorControl"],
    "commands": ["print"],
    "functions": ["isWeekend"]
  }
}
```

- `where` is the path that stands in the message, with `*` for anything. Leave it out to turn the rule off everywhere.
- `extraKeys` are keys that an extension or your own code reads. Keys that begin with `x-` need no line here.
- `names` are the names your code gives to `controls`, `cells`, `panels`, `views`, `checks`, `scripts`, `icons`, `commands` and
  `functions`. The linter cannot see the code, so it checks only the kinds that are listed here.

### In GitHub Actions

```yaml
- uses: actions/checkout@v4
  with:
    fetch-depth: 0
- run: dotnet tool restore
- run: dotnet tool run eavfw-manifest lint src/MyApp.Models --format github --since origin/${{ github.base_ref || 'main' }}
```

### When the complete manifest is made

The generation tells the errors of `lint` as warnings, so that an app that was fine yesterday does not stop today. Only a file that
cannot be read as JSON stops it, and what the manifest cannot be made without. Of the warnings it tells only how many there are.

### Help in the editor

`eavfw-manifest lint --write-schema src/MyApp.Models/manifest.schema.json` writes a JSON schema with all keys and what they mean. Point
at it with `"$schema": "./manifest.schema.json"` at the top of the manifest. Keep that name: another file that begins with `manifest.`
is taken as a part of the manifest.

### Add a rule

A rule is one class in `Lint/Rules` that is built on `LintRule`. There is no list to add it to. Its example has a manifest that breaks
the rule and one that does not. `--explain` shows them, and the tests run them.

## What the tool says about a manifest

- `Warning: The view 'Open' of the entity 'Order' has the column 'Citty', …`: a view or a form names an attribute the entity
  does not have. The complete manifest is still made.
- `The entity 'Order' has no pluralName, …`: a warning when the complete manifest is made. `sql` stops, because the name of the
  table comes from it.
- `sql` leaves out `init-systemadmin.sql` when the manifest has no entity `Identity`, and says so. With
  `--generate-permissions true` it stops instead.

`install <package> --version <version>` installs that version, also a preview. Without it the newest version that is not a preview
is installed.

Options have dashes, such as `--generate-permissions` and `--short-name`. The older names, `GeneratePermissions` and `ShortName`,
still work.

## Databases other than SQL Server

`sql` and `sql apply` work with SQL Server unless `--data-source` says `PostgreSql` or `Sqlite`.

```sh
# Write the scripts
eavfw-manifest sql src/MyApp.Models --data-source PostgreSql

# Create the database if it is missing, bring it up to the latest manifest, then add the first administrator
eavfw-manifest sql apply --data-source PostgreSql --connection-string "Host=localhost;Database=myapp;Username=postgres" \
  --project src/MyApp.Models -i obj/dbinit/init-systemadmin.sql \
  -v DBSchema=dbo UserGuid=... SystemAdminSecurityGroupId=... UserName=... UserEmail=... UserPrincipalName=...
```

- `--case-sensitive` keeps upper and lower case apart in PostgreSQL. Use it with both commands when the app has
  `UseEAVPostgreSql(…, caseInsensitive: false)`.
- `--project` upgrades a database that already has tables, on both sources. For SQLite it is the only way:
  the `init.sql` for SQLite is for an empty database.
- `UserGuid` and `SystemAdminSecurityGroupId` must be guids. Write `UserName`, `UserEmail` and `UserPrincipalName` as they are,
  also with a `'` in them. Other values are put into the script unchanged.
