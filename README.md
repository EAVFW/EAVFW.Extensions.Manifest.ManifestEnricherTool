# EAVFW.Extensions.Manifest.ManifestEnricherTool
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
