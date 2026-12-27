# MyPlugin

A NullWave plugin made from the `nullwave-plugin` template.

- `MyPlugin/plugin.json`: identity, provider kinds, permissions, allowed web domains.
- `MyPlugin/Provider.cs`: the plugin.
- `MyPlugin.Tests`: tests that run against a fake host, no NullWave needed (`dotnet test`).

Build with `dotnet build MyPlugin -c Release`, then copy the output folder (the `.dll` and `plugin.json`) into NullWave via
Settings > Integrations > More > Install from folder…. See the NullWave plugin authoring guide for the manifest and permissions.
