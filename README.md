# Rhino PowerToys

`Ctrl + click` to [read the docs](https://jhauga.github.io/rhino3d-powertoys/).

![Rhino PowerToys logo](docs/assets/logo.svg)

A Rhino 8 plugin that hosts small modules, each one turned on or off by
itself from one dashboard: Rhino behavior from earlier versions brought back,
quality-of-life tools, and other installed plug-ins.

Current version: `1.0.0-alpha.0.0.0` (see [CHANGELOG.md](CHANGELOG.md)).

## Getting Started

1. **Download.** Clone the repository:

   ```shell
   git clone https://github.com/jhauga/rhino3d-powertoys.git
   cd rhino3d-powertoys
   ```

2. **Install.** Install the .NET 8 SDK (or newer) and Rhino 8 for Windows,
   service release 8.20 or later, then build the plugin:

   ```shell
   dotnet build src/RhinoPowerToys/RhinoPowerToys.csproj -c Release
   ```

   The plugin builds to `src/RhinoPowerToys/bin/Release/net8.0/RhinoPowerToys.rhp`.

3. **Run.** Drag `RhinoPowerToys.rhp` from the build output onto an open
   Rhino window. Rhino loads it and loads it again every time Rhino starts.
   To try a build without registering it, start Rhino from a command prompt
   with `RHINO_PACKAGE_DIRS` set to the build output:

   ```bat
   set "RHINO_PACKAGE_DIRS=%CD%\src\RhinoPowerToys\bin\Release\net8.0\"
   "C:\Program Files\Rhino 8\System\Rhino.exe"
   ```

4. **Check it works.** Type `PowerToys` at Rhino's command line. Rhino
   prints:

   ```text
   PowerToys: Rhino PowerToys 1.0.0-alpha.0.0.0
   ```

Rebuilding while Rhino is open works: a running Rhino keeps the loaded `.rhp`
locked, so the build moves the locked file aside (as
`RhinoPowerToys.rhp.locked-*`) and writes a fresh one next to it. The new
build loads on the next Rhino start.

## Documentation

The full documentation is on the [site](https://jhauga.github.io/rhino3d-powertoys/).

## License

MIT. See [LICENSE](LICENSE).
