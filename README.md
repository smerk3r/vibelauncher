# VibeLauncher

A Windows desktop launcher for Minecraft: Java Edition.

## Features in this preview
- Dark green WPF interface with a custom VibeLauncher application icon.
- Local offline profiles saved in the user's AppData folder.
- Minecraft version list refresh and real game launch through CmlLib.Core.
- Modrinth mod search and download for Fabric, Forge, NeoForge and Quilt (installs the selected compatible JAR into the default `.minecraft/mods` folder).
- Import of Modrinth `.mrpack` files into separate VibeLauncher instances, including downloads and overrides.
- Local PNG skin storage and preview.

## Important limitations
- Offline profiles do not provide a Minecraft license or bypass Microsoft authentication.
- Microsoft / Ely.by sign-in and online skin publishing are not implemented yet. The skin page stores a local PNG only; it does not change a player's account skin.
- Modpack import downloads files and overrides, but automatic Fabric/Forge/NeoForge installation and launching each isolated instance are not implemented yet.
- Mods are installed into the default `.minecraft/mods` directory. Check that the selected mod loader and game version match your Minecraft installation.

## Build
Windows 10/11 and .NET 8 SDK:
```powershell
dotnet restore .\VibeLauncher\VibeLauncher.csproj
python -m pip install pillow
python tools/generate_icon.py
dotnet publish .\VibeLauncher\VibeLauncher.csproj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true
```

The executable is produced under `VibeLauncher\bin\Release\net8.0-windows\win-x64\publish\VibeLauncher.exe`.
