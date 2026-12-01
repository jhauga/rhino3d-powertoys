# Installation

Rhino Power Toys runs in Rhino 8 for Windows, service release 8.20 or later,
on .NET 8 or .NET 10. It is one plug-in file, `RhinoPowerToys.rhp`, with a
toolbar file, `RhinoPowerToys.rui`, that stays beside it.

## Build from source

Install the .NET 8 SDK (or newer), then build:

```shell
git clone https://github.com/jhauga/rhino3d-powertoys.git
cd rhino3d-powertoys
dotnet build src/RhinoPowerToys/RhinoPowerToys.csproj -c Release
```

The build writes `RhinoPowerToys.rhp`, `RhinoPowerToys.deps.json` and
`RhinoPowerToys.rui` to `src/RhinoPowerToys/bin/Release/net8.0/`.

## Install

Pick one of three ways.

### Drag and drop

Drag `RhinoPowerToys.rhp` from the build output onto an open Rhino window.
Rhino loads it, registers it in place, and loads it again every time Rhino
starts. Keep `RhinoPowerToys.rui` in the same folder: Rhino opens the
Custom toolbar from there.

### Try a build without registering it

Start Rhino from a command prompt with `RHINO_PACKAGE_DIRS` set to the build
output. Rhino loads the plug-in for that session only.

```bat
set "RHINO_PACKAGE_DIRS=%CD%\src\RhinoPowerToys\bin\Release\net8.0\"
"C:\Program Files\Rhino 8\System\Rhino.exe"
```

### Package (yak)

Build a package with the `Yak.exe` that ships with Rhino, then install it
from the folder it was built in:

```bash
mkdir -p dist/misc
cp src/RhinoPowerToys/bin/Release/net8.0/RhinoPowerToys.rhp dist/
cp src/RhinoPowerToys/bin/Release/net8.0/RhinoPowerToys.deps.json dist/
cp src/RhinoPowerToys/bin/Release/net8.0/RhinoPowerToys.rui dist/
cp manifest.yml docs/assets/icon.png dist/
cp README.md dist/misc/README.md
cp LICENSE dist/misc/LICENSE.txt
cd dist
"/c/Program Files/Rhino 8/System/Yak.exe" build
"/c/Program Files/Rhino 8/System/Yak.exe" install --source "$(pwd -W)" rhino-powertoys 1.0.0-alpha.0.0.0
```

`yak build` writes `rhino-powertoys-1.0.0-alpha.0.0.0-rh8_20-any.yak`.
Rhino looks for new packages only when it starts, so restart Rhino after
installing. To remove the package, run `Yak.exe uninstall rhino-powertoys`.

## Check it works

Type `PowerToys` at Rhino's command line. The Power Toys window opens, and
Rhino prints:

```text
Power Toys: Rhino Power Toys 1.0.0-alpha.0.0.0
```

The Custom tab appears when Rhino starts, and a tip about filling it is
printed once.

## Rebuilding while Rhino is open

A running Rhino keeps the loaded `.rhp` locked. The build moves the locked
file aside, as `RhinoPowerToys.rhp.locked-*`, and writes a fresh one next to
it. The new build loads on the next Rhino start. The moved files can be
deleted once Rhino is closed.

## Uninstall

- Installed by drag and drop: open Options > Plug-ins and clear the Enabled
  box of RhinoPowerToys, so Rhino no longer loads it, then delete the build
  folder if you like.
- Installed as a package: `Yak.exe uninstall rhino-powertoys`, then restart
  Rhino.

Settings are kept with Rhino's other plug-in settings, under
`%APPDATA%\McNeel\Rhinoceros\8.0\Plug-ins\RhinoPowerToys (<plug-in id>)\`.

[Back to the overview](index.md)
