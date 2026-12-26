# eavfw

The command line of [EAVFW](https://docs.eavfw.com). You make a business app from one file, `manifest.json`, and this tool checks it and
makes from it what the app runs on. It is written for a coding agent, and it is as easy to read for you.

New apps have it already. In another app:

```sh
dotnet new tool-manifest       # only if the app has no .config/dotnet-tools.json
dotnet tool install eavfw
```

It needs the .NET 10 SDK. The commands find the model from every folder of the app.

| Command | What it does |
| --- | --- |
| `dotnet eavfw generate` | Checks the manifest, makes `obj/manifest.g.json`, and says what changes in the tables. With an error it writes nothing |
| `dotnet eavfw lint` | Looks for mistakes in the manifest, the kept versions and the project. It changes nothing |
| `dotnet eavfw show` | Shows the entities and the versions. `show "Company"` shows one with its columns, types, views and forms |
| `dotnet eavfw new-version` | Keeps this version in `manifests/`, and begins the next. Your other edits stay |
| `dotnet eavfw skill` | Writes the skill for coding agents to the app |
| `dotnet eavfw mcp` | Gives `generate`, `lint`, `show` and `new-version` to an agent as tools over MCP |

## After a change in the manifest

```
$ dotnet eavfw generate
Made src/Crm.Models/obj/manifest.g.json, version 1.0.1.

Tables, compared with version 1.0.0 in the local database:
  + Companies       new table
  + Contacts.Phone  new column, text of 40

Next: Start the app again with "aspire start". The tables are changed when it starts.
```

The sign before a line: `+` is made, `~` is changed, `-` is no longer in the model but stays with its data, and `=` does nothing in the
database.

A database runs each version of the model once. If the local database has this version already, `generate` stops and says so. Then run
`dotnet eavfw new-version`. You can do it before or after your change.

## For a program

Every command but `mcp` takes `--json`. Then stdout has one JSON object and nothing else. All other output is on stderr.

```json
{
  "ok": false,
  "command": "generate",
  "summary": "Not made: 1 error in the manifest.",
  "findings": [
    {
      "code": "lookup-to-unknown-entity",
      "severity": "error",
      "file": "src/Crm.Models/manifest.json",
      "line": 18,
      "column": 67,
      "path": "entities/Contact/attributes/Company",
      "message": "it points at 'Compani', but there is no entity 'Compani'. The complete manifest cannot be made.",
      "fix": "Write 'Company'."
    }
  ],
  "changes": [],
  "written": [],
  "next": ["Correct it, and run \"dotnet eavfw generate\" again. Do not start the app before that."]
}
```

Files are named from the root of the app. `dotnet eavfw lint --explain <code>` tells more about a rule and has an example.

| Exit code | Meaning |
| --- | --- |
| 0 | Done. There can be warnings |
| 1 | Something must be corrected first. `findings` and `next` say what |
| 2 | The command was called wrong, or there is no model here |
| 3 | The tool failed. The error is on stderr |
