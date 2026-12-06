# VibeLauncher

A Windows desktop launcher project for Minecraft: Java Edition.

## Current preview

- WPF desktop interface with a dark green Minecraft-inspired theme.
- Offline profile name input.
- Version selection by version ID.
- Uses CmlLib.Core to download/install a selected Minecraft version and start the real Minecraft Java process in a separate window.

## Requirements

- Windows 10/11
- .NET 8 SDK
- Internet connection for downloading game files and dependencies
- A valid Minecraft Java installation/account for online play and multiplayer servers that require authentication

## Build

Open `VibeLauncher/VibeLauncher.csproj` in Visual Studio 2022 (or newer), restore NuGet packages, then build for `win-x64`.

To publish a self-contained executable from PowerShell:

```powershell
dotnet publish .\VibeLauncher\VibeLauncher.csproj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true
```

The executable is produced under `VibeLauncher\bin\Release\net8.0-windows\win-x64\publish\VibeLauncher.exe`.

## Important notes

- Offline profiles are for local/offline sessions only. They do not provide a Minecraft license or bypass Microsoft authentication. Many multiplayer servers require an authenticated account.
- Microsoft and Ely.by account flows, skin-provider integration, Modrinth modpack management, Fabric/Forge/NeoForge installers, automatic launcher self-updates, and a full build editor are planned but are not implemented in this preview.
- The launcher itself does not bundle Minecraft game files. It downloads game files through the launcher library when requested.
