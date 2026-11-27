# Build from source

Use Windows, the .NET 10 SDK and the .NET Framework 4.8 Developer Pack. Install Valheim and the Valheim BepInEx pack specified in the [package manifest](../Thunderstore/manifest.json). The mod targets .NET Framework 4.8. The two repair test projects target .NET 10.

## Build and install a local debug copy

Run the following command from the repository root in PowerShell. The build reads the game and BepInEx assemblies from the Steam installation configured in [environment.props](../environment.props).

```powershell
dotnet build RepairRequireMaterials.sln -c Debug -p:DeployToGame=true
```

For another Steam library, set `ValheimGamePath` in your local copy of `environment.props`. The default is `C:\Program Files (x86)\Steam\steamapps\common\Valheim`. If you use a separate BepInEx profile, set `BepInExPath` to that profile's `BepInEx` directory and `CopyOutputDLLPath` to its `plugins` directory.

The build merges ServerSync and YamlDotNet into `bin/Debug/RepairRequiresMaterials.dll`. With `DeployToGame=true`, it then overwrites the DLL of that name in the configured plugins directory. Use `-p:DeployToGame=false` for a compile-only build.

## Check repair behavior

```powershell
dotnet run --project tests/RepairCostChecks/RepairCostChecks.csproj
dotnet run --project tests/GalleonRepairChecks/GalleonRepairChecks.csproj
```

These console tests run the repair rules against in-memory inventories and players. Separate checks use the original game and mod DLLs to exercise the optional integrations. See [Artisan Mastery storage checks](../tools/ArtisanStorageChecks/README.md) and [Path of Valheiman checks](../tools/PathOfValheimanChecks/README.md).

For an in-game check, damage a piece of equipment, open its crafting station and compare the material counts shown beside the repair button with the amounts spent. Check client/server behavior with the same build installed on both.

## Build release packages

```powershell
dotnet build RepairRequireMaterials.sln -c Release
```

The packaging targets read the merged DLL version, update `Thunderstore/manifest.json` and write `RepairRequiresMaterials_v<version>.zip` to both `Thunderstore/` and `Nexus/`. The Thunderstore ZIP includes the root README, changelog, manifest, icon, English translation and plugin DLL. The Nexus ZIP contains the plugin DLL.
