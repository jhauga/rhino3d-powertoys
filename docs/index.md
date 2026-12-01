# Rhino PowerToys

![Rhino PowerToys logo](assets/logo.svg)

A Rhino 8 plugin that hosts small modules, each one turned on or off by
itself from one dashboard: Rhino behavior from earlier versions brought back,
quality-of-life tools, and other installed plug-ins.

Current version: `1.0.0-alpha.0.0.0`.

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

3. **Run.** Drag `src/RhinoPowerToys/bin/Release/net8.0/RhinoPowerToys.rhp`
   onto an open Rhino window. Rhino loads it and loads it again every time
   Rhino starts.
4. **Check it works.** Type `PowerToys` at Rhino's command line. The
   PowerToys window opens, and Rhino prints:

   ```text
   PowerToys: Rhino PowerToys 1.0.0-alpha.0.0.0
   ```

## Pages

- [Known limits](known-limits.md)
- [Source code](https://github.com/jhauga/rhino3d-powertoys)
- [Changelog](https://github.com/jhauga/rhino3d-powertoys/blob/main/CHANGELOG.md)
