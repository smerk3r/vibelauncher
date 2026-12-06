# VibeLauncher

A Windows desktop launcher for Minecraft: Java Edition.

## Current preview features
- Dark WPF desktop interface and generated application icon.
- Local offline profiles stored in the user's AppData folder.
- Minecraft version list refresh and game launch through CmlLib.Core.
- Modrinth mod search and JAR download for Fabric, Forge, NeoForge and Quilt.
- Import of Modrinth `.mrpack` files into separate VibeLauncher instance folders.
- Local PNG skin storage and preview.
- Separate WPF uninstaller interface with a confirmation step, animated progress, optional removal of VibeLauncher settings, and a cancellation thank-you screen.
- Inno Setup installer definition for a per-user Windows install, Start Menu shortcut, optional desktop shortcut, and Windows Apps & Features registration.
- GitHub Actions workflow intended to build the launcher, uninstaller, and Windows setup executable.

## Important limitations
- Offline profiles do not provide a Minecraft license and do not bypass Microsoft authentication.
- Microsoft / Ely.by authentication and online skin publishing are not implemented. The skin page stores a local PNG only; it does not change an account skin.
- Modpack import downloads files and overrides, but automatic Fabric/Forge/NeoForge installation and launching isolated instances are not implemented.
- Mods are currently installed into the default `.minecraft/mods` folder. Match the mod loader and game version yourself.
- The standalone uninstaller UI is present in the source. The installer currently registers the standard Inno Setup uninstaller in Windows; the custom UI is also installed as a separate Start Menu shortcut. Full hand-off from Apps & Features to the custom confirmation window still needs integration and verification.
- No ad-server listings or sponsored server placements are included.

## Build locally

Windows 10/11 with .NET 8 SDK and Inno Setup 6:

```powershell
dotnet restore .\VibeLauncher\VibeLauncher.csproj
dotnet restore .\VibeLauncher.Uninstaller\VibeLauncher.Uninstaller.csproj
python -m pip install pillow
python tools/generate_icon.py
dotnet publish .\VibeLauncher\VibeLauncher.csproj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true
dotnet publish .\VibeLauncher.Uninstaller\VibeLauncher.Uninstaller.csproj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\VibeLauncher.iss
```

The installer is written to `artifacts\VibeLauncher-Setup.exe` when the Inno Setup script completes successfully.
